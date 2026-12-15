using System;
using System.IO;
using System.Security.Cryptography;

// Pure file transaction; Unity imports only the committed destination.
public static class TownExportCopy
{
    public static void Ensure(string source, string destination)
    {
        if (File.Exists(destination)) { Verify(source, destination); return; }
        string staging = destination + "." + Guid.NewGuid().ToString("N") + ".staging~";
        try
        {
            using (var input = File.OpenRead(source))
            using (var output = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(true);
            }
            Verify(source, staging);
            try { File.Move(staging, destination); }
            catch (IOException)
            {
                if (!File.Exists(destination)) throw;
                Verify(source, destination);
            }
        }
        finally
        {
            if (File.Exists(staging)) File.Delete(staging);
        }
    }
    static void Verify(string source, string destination)
    {
        using (var hash = SHA256.Create())
        using (var input = File.OpenRead(source))
        using (var output = File.OpenRead(destination))
            if (Convert.ToBase64String(hash.ComputeHash(input)) != Convert.ToBase64String(hash.ComputeHash(output)))
                throw new IOException("Town export differs from its source. Preserve it and use a new core version.");
    }
}