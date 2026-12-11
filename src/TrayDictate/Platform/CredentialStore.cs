using System.Runtime.InteropServices;
using System.Text;

namespace TrayDictate.Platform;

/// <summary>The API key lives in Windows Credential Manager, encrypted per user, never in the config file.</summary>
static class CredentialStore
{
    public const string Target = "TrayDictate/ElevenLabs";
    public const string EnvVar = "ELEVENLABS_API_KEY";
    const int CRED_TYPE_GENERIC = 1;
    const int CRED_PERSIST_LOCAL_MACHINE = 2;

    public static (string? Key, string Source) Lookup()
    {
        var env = Environment.GetEnvironmentVariable(EnvVar);
        if (!string.IsNullOrWhiteSpace(env)) return (env.Trim(), $"the {EnvVar} environment variable");
        var stored = Read();
        return stored != null ? (stored, "Windows Credential Manager") : (null, "");
    }

    public static string? Read()
    {
        if (!CredReadW(Target, CRED_TYPE_GENERIC, 0, out var p)) return null;
        try
        {
            var cred = Marshal.PtrToStructure<CREDENTIAL>(p);
            if (cred.CredentialBlob == IntPtr.Zero || cred.CredentialBlobSize == 0) return null;
            return Marshal.PtrToStringUni(cred.CredentialBlob, (int)cred.CredentialBlobSize / 2).Trim();
        }
        finally { CredFree(p); }
    }

    public static void Write(string key)
    {
        // UTF-16, matching what cmdkey /generic stores, so either tool can set the key.
        var blob = Encoding.Unicode.GetBytes(key);
        var handle = GCHandle.Alloc(blob, GCHandleType.Pinned);
        try
        {
            var cred = new CREDENTIAL
            {
                Type = CRED_TYPE_GENERIC,
                TargetName = Target,
                UserName = "elevenlabs",
                CredentialBlobSize = (uint)blob.Length,
                CredentialBlob = handle.AddrOfPinnedObject(),
                Persist = CRED_PERSIST_LOCAL_MACHINE,
            };
            if (!CredWriteW(ref cred, 0)) throw new InvalidOperationException($"CredWrite failed ({Marshal.GetLastWin32Error()})");
        }
        finally { handle.Free(); }
    }

    public static void Delete() => CredDeleteW(Target, CRED_TYPE_GENERIC, 0);

    public static string Mask(string key) => key.Length <= 4 ? "****" : $"…{key[^4..]}";

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct CREDENTIAL
    {
        public uint Flags;
        public int Type;
        public string TargetName;
        public string? Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        public uint CredentialBlobSize;
        public IntPtr CredentialBlob;
        public int Persist;
        public uint AttributeCount;
        public IntPtr Attributes;
        public string? TargetAlias;
        public string? UserName;
    }

    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredReadW(string target, int type, int flags, out IntPtr cred);
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredWriteW(ref CREDENTIAL cred, int flags);
    [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredDeleteW(string target, int type, int flags);
    [DllImport("advapi32")] static extern void CredFree(IntPtr cred);
}
