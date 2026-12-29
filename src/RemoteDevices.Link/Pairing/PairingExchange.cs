using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement.JPake;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using RemoteDevices.Link.Messages;
using RemoteDevices.Link.Transport;

namespace RemoteDevices.Link.Pairing;

/// <summary>
/// Comprueba que los dos lados tienen el mismo código sin que el código viaje, con J-PAKE (RFC 8236) de BouncyCastle.
/// Quien escuche o haga de otro PC no aprende nada que le sirva para probar códigos por su cuenta: solo puede probar uno
/// por intento, y los intentos se cuentan.
/// </summary>
/// <remarks>
/// El acuerdo va atado a esta conexión cifrada y a las huellas de los dos PC. Si alguien se pone en medio, cada lado ve
/// una conexión distinta y el código correcto tampoco sirve.
/// </remarks>
internal static class PairingExchange
{
    // Grupo de 3072 bits: cada número ocupa 384 bytes.
    private const int MaximumNumber = 384;

    private const int MaximumTag = 32;

    public static void AsAgent(MessagePipe pipe, string code, Identity.PeerId me)
    {
        var (mine, theirs) = Names(pipe, agent: me, viewer: pipe.Channel.Peer, amAgent: true);
        JPakeParticipant participant = Create(mine, code);

        // La biblioteca pide preparar cada paso propio antes de revisar el del otro; se envía después de revisarlo.
        ReadOnlyMemory<byte> round1 = WriteRound1(participant.CreateRound1PayloadToSend());
        Check(() => participant.ValidateRound1PayloadReceived(ReadRound1(pipe.Expect(MessageType.PairingRound1), theirs)));
        pipe.Write(MessageType.PairingRound1, round1.Span);

        ReadOnlyMemory<byte> round2 = WriteRound2(participant.CreateRound2PayloadToSend());
        Check(() => participant.ValidateRound2PayloadReceived(ReadRound2(pipe.Expect(MessageType.PairingRound2), theirs)));
        pipe.Write(MessageType.PairingRound2, round2.Span);

        // El visor demuestra primero que tiene el código; quien no lo tenga se va sin la prueba de este lado.
        BigInteger key = participant.CalculateKeyingMaterial();
        ReadOnlyMemory<byte> confirmation = WriteRound3(participant.CreateRound3PayloadToSend(key));
        Check(() => participant.ValidateRound3PayloadReceived(ReadRound3(pipe.Expect(MessageType.PairingConfirmation), theirs), key));
        pipe.Write(MessageType.PairingConfirmation, confirmation.Span);
    }

    public static void AsViewer(MessagePipe pipe, string code, Identity.PeerId me)
    {
        var (mine, theirs) = Names(pipe, agent: pipe.Channel.Peer, viewer: me, amAgent: false);
        JPakeParticipant participant = Create(mine, code);
        pipe.Write(MessageType.PairingRound1, WriteRound1(participant.CreateRound1PayloadToSend()).Span);
        Check(() => participant.ValidateRound1PayloadReceived(ReadRound1(pipe.Expect(MessageType.PairingRound1), theirs)));
        pipe.Write(MessageType.PairingRound2, WriteRound2(participant.CreateRound2PayloadToSend()).Span);
        Check(() => participant.ValidateRound2PayloadReceived(ReadRound2(pipe.Expect(MessageType.PairingRound2), theirs)));
        BigInteger key = participant.CalculateKeyingMaterial();
        pipe.Write(MessageType.PairingConfirmation, WriteRound3(participant.CreateRound3PayloadToSend(key)).Span);
        Check(() => participant.ValidateRound3PayloadReceived(ReadRound3(pipe.Expect(MessageType.PairingConfirmation), theirs), key));
    }

    /// <summary>
    /// Nombre de cada lado dentro del acuerdo. No se lee del otro: se calcula aquí con lo que esta conexión muestra, y si
    /// no coincide con lo que calculó él, sus pruebas no valen.
    /// </summary>
    private static (string Mine, string Theirs) Names(MessagePipe pipe, Identity.PeerId agent, Identity.PeerId viewer, bool amAgent)
    {
        string session = $"{Convert.ToHexStringLower(pipe.Channel.Binding)}/{agent}/{viewer}";
        string agentName = $"agent/{session}";
        string viewerName = $"viewer/{session}";
        return amAgent ? (agentName, viewerName) : (viewerName, agentName);
    }

    private static JPakeParticipant Create(string name, string code) =>
        new(name, code.ToCharArray(), JPakePrimeOrderGroups.NIST_3072, new Sha256Digest(), new SecureRandom());

    private static void Check(Action validate)
    {
        try
        {
            validate();
        }
        catch (Exception error) when (error is CryptoException or ArithmeticException or ArgumentException or InvalidOperationException)
        {
            throw new LinkException(LinkProblem.WrongCode, "El código no coincide.", error);
        }
    }

    private static ReadOnlyMemory<byte> WriteRound1(JPakeRound1Payload payload) => WriteNumbers(
        [payload.Gx1, payload.Gx2, .. payload.KnowledgeProofForX1, .. payload.KnowledgeProofForX2]);

    private static JPakeRound1Payload ReadRound1(Message message, string sender)
    {
        BigInteger[] n = ReadNumbers(message, 6);
        return new JPakeRound1Payload(sender, n[0], n[1], [n[2], n[3]], [n[4], n[5]]);
    }

    private static ReadOnlyMemory<byte> WriteRound2(JPakeRound2Payload payload) =>
        WriteNumbers([payload.A, .. payload.KnowledgeProofForX2s]);

    private static JPakeRound2Payload ReadRound2(Message message, string sender)
    {
        BigInteger[] n = ReadNumbers(message, 3);
        return new JPakeRound2Payload(sender, n[0], [n[1], n[2]]);
    }

    // La biblioteca guarda esta marca como un entero con signo, así que puede ser negativa.
    private static ReadOnlyMemory<byte> WriteRound3(JPakeRound3Payload payload) =>
        new PayloadWriter().Bytes(payload.MacTag.ToByteArray()).Written;

    private static JPakeRound3Payload ReadRound3(Message message, string sender)
    {
        PayloadReader reader = message.Read();
        ReadOnlySpan<byte> tag = reader.Bytes(MaximumTag);
        reader.End();
        return tag.IsEmpty ? throw PayloadReader.Malformed() : new JPakeRound3Payload(sender, new BigInteger(tag.ToArray()));
    }

    private static ReadOnlyMemory<byte> WriteNumbers(BigInteger[] numbers)
    {
        var writer = new PayloadWriter();
        foreach (BigInteger number in numbers)
        {
            writer.Bytes(number.ToByteArrayUnsigned());
        }

        return writer.Written;
    }

    private static BigInteger[] ReadNumbers(Message message, int count)
    {
        PayloadReader reader = message.Read();
        var numbers = new BigInteger[count];
        for (int index = 0; index < count; index++)
        {
            numbers[index] = new BigInteger(1, reader.Bytes(MaximumNumber));
        }

        reader.End();
        return numbers;
    }
}
