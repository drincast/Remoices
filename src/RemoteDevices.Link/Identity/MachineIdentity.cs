using System.Security.Cryptography;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace RemoteDevices.Link.Identity;

/// <summary>
/// Clave propia de este PC. Se crea una vez y no sale de él: los demás solo ven la parte pública, dentro de un
/// certificado que se firma a sí mismo. Nadie confía en ese certificado por su firma, sino por su huella, que se
/// guarda al emparejar.
/// </summary>
public sealed class MachineIdentity
{
    // Las fechas no se comprueban: la confianza se retira olvidando el PC, no esperando a que caduque.
    private static readonly DateTime ValidFrom = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ValidTo = new(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private MachineIdentity(Ed25519PrivateKeyParameters key)
    {
        PrivateKey = key;
        Ed25519PublicKeyParameters publicKey = key.GeneratePublicKey();
        Id = PeerId.FromPublicKey(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(publicKey).GetDerEncoded());

        // Sin nombre del equipo dentro: el certificado lo ve cualquiera que se conecte, emparejado o no.
        var name = new X509Name("CN=RemoteDevices");
        var certificate = new X509V3CertificateGenerator();
        certificate.SetSerialNumber(BigInteger.One);
        certificate.SetIssuerDN(name);
        certificate.SetSubjectDN(name);
        certificate.SetNotBefore(ValidFrom);
        certificate.SetNotAfter(ValidTo);
        certificate.SetPublicKey(publicKey);
        Certificate = certificate.Generate(new Asn1SignatureFactory("Ed25519", key)).GetEncoded();
    }

    public PeerId Id { get; }

    internal Ed25519PrivateKeyParameters PrivateKey { get; }

    internal byte[] Certificate { get; }

    public static MachineIdentity Create() => new(new Ed25519PrivateKeyParameters(new SecureRandom()));

    /// <summary>Con una clave ya conocida: para comprobar que Android hace el mismo certificado.</summary>
    internal static MachineIdentity FromSecret(byte[] secret) => new(new Ed25519PrivateKeyParameters(secret));

    /// <summary>Lee la clave guardada o crea una. Si el archivo está dañado falla, para no cambiar de identidad sin avisar.</summary>
    public static MachineIdentity LoadOrCreate(string file)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        if (!File.Exists(file))
        {
            MachineIdentity created = Create();
            byte[] secret = PrivateKeyInfoFactory.CreatePrivateKeyInfo(created.PrivateKey).GetDerEncoded();
            PrivateFile.Write(file, SecretProtector.Protect(secret));
            CryptographicOperations.ZeroMemory(secret);
            return created;
        }

        byte[] saved = SecretProtector.Unprotect(File.ReadAllBytes(file));
        try
        {
            return PrivateKeyFactory.CreateKey(saved) is Ed25519PrivateKeyParameters key
                ? new MachineIdentity(key)
                : throw new InvalidDataException($"La identidad guardada en {file} no es de este programa.");
        }
        catch (Exception error) when (error is ArgumentException or IOException or SecurityUtilityException)
        {
            throw new InvalidDataException($"La identidad guardada en {file} está dañada.", error);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(saved);
        }
    }
}
