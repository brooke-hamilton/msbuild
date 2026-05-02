// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

#if NET
using System;
using System.IO;

namespace Microsoft.Build.UnitTests.Shared
{
    /// <summary>
    /// Test scope that creates a real temp directory plus a symlink pointing at it,
    /// chdirs into the real path and sets <c>PWD</c> to the symlinked path. Disposing
    /// restores the original cwd / <c>PWD</c> and deletes the temp directories.
    /// </summary>
    /// <remarks>
    /// Used to exercise the logical-cwd handling that resolves issue #13672 (MSBuild
    /// path inconsistency under symlinks on Linux).
    /// </remarks>
    public sealed class SymlinkCwdScope : IDisposable
    {
        private readonly string _origCwd;
        private readonly string? _origPwd;

        public string RealDir { get; }

        public string LinkDir { get; }

        public SymlinkCwdScope()
        {
            _origCwd = Directory.GetCurrentDirectory();
            _origPwd = Environment.GetEnvironmentVariable("PWD");

            RealDir = Path.Combine(Path.GetTempPath(), "msb_real_" + Guid.NewGuid().ToString("N"));
            LinkDir = Path.Combine(Path.GetTempPath(), "msb_link_" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(RealDir);
            try
            {
                Directory.CreateSymbolicLink(LinkDir, RealDir);
            }
            catch (IOException)
            {
                // Symlink already exists (race condition) or we lack permissions.
                // Clean up and rethrow to fail the test fast.
                try { Directory.Delete(RealDir, recursive: true); } catch { }
                throw;
            }
            catch (UnauthorizedAccessException)
            {
                // Insufficient permissions to create symlinks.
                try { Directory.Delete(RealDir, recursive: true); } catch { }
                throw;
            }

            Directory.SetCurrentDirectory(RealDir);
            Environment.SetEnvironmentVariable("PWD", LinkDir);
        }

        public void Dispose()
        {
            try { Directory.SetCurrentDirectory(_origCwd); } catch { }
            Environment.SetEnvironmentVariable("PWD", _origPwd);

            // Delete the symlink directory entry (not the target). On some platforms,
            // File.Delete works for directory symlinks, but Directory.Delete is more portable.
            try
            {
                if (Directory.Exists(LinkDir) || File.Exists(LinkDir))
                {
                    // Remove symlink without recursing (we don't want to delete RealDir's contents)
                    Directory.Delete(LinkDir, recursive: false);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Best effort cleanup. Log would be ideal but this is a test helper.
                // Swallowing exceptions here risks test pollution from leftover temp dirs.
                System.Diagnostics.Debug.WriteLine($"Failed to delete symlink {LinkDir}: {ex.Message}");
            }

            try
            {
                if (Directory.Exists(RealDir))
                {
                    Directory.Delete(RealDir, recursive: true);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Files might be locked by other processes. Log for diagnostics.
                System.Diagnostics.Debug.WriteLine($"Failed to delete real directory {RealDir}: {ex.Message}");
            }
        }
    }
}
#endif
