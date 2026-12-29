using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace RemoteDevices.Link.Identity;

/// <summary>
/// Protege la clave en el disco. Windows la cifra para el usuario actual (DPAPI), así una copia del archivo no sirve en
/// otro PC. Linux no tiene algo equivalente en todos los escritorios: allí la protegen los permisos del archivo.
/// </summary>
internal static partial class SecretProtector
{
    private const uint NoPrompt = 1;

    public static byte[] Protect(byte[] secret) => OperatingSystem.IsWindows() ? Transform(secret, protect: true) : [.. secret];

    public static byte[] Unprotect(byte[] stored) => OperatingSystem.IsWindows() ? Transform(stored, protect: false) : [.. stored];

    [SupportedOSPlatform("windows")]
    private static unsafe byte[] Transform(byte[] data, bool protect)
    {
        fixed (byte* pointer = data)
        {
            var input = new Blob { Length = (uint)data.Length, Data = (nint)pointer };
            Blob output = default;
            bool done = protect
                ? CryptProtectData(in input, 0, 0, 0, 0, NoPrompt, ref output)
                : CryptUnprotectData(in input, 0, 0, 0, 0, NoPrompt, ref output);
            if (!done)
            {
                throw new InvalidDataException(
                    "Windows no pudo abrir la identidad guardada de este PC.",
                    new Win32Exception(Marshal.GetLastPInvokeError()));
            }

            try
            {
                return new ReadOnlySpan<byte>((void*)output.Data, (int)output.Length).ToArray();
            }
            finally
            {
                new Span<byte>((void*)output.Data, (int)output.Length).Clear();
                LocalFree(output.Data);
            }
        }
    }

    [LibraryImport("crypt32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptProtectData(
        in Blob input, nint description, nint entropy, nint reserved, nint prompt, uint flags, ref Blob output);

    [LibraryImport("crypt32", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptUnprotectData(
        in Blob input, nint description, nint entropy, nint reserved, nint prompt, uint flags, ref Blob output);

    [LibraryImport("kernel32")]
    private static partial nint LocalFree(nint memory);

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public uint Length;
        public nint Data;
    }
}
