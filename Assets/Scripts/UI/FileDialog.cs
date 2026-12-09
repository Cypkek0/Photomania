using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PhotoMania.UI
{
    /// <summary>
    /// The system "Open files" dialog for photos: Explorer on Windows (comdlg32), Finder on macOS (osascript).
    /// Blocks until the player picks or cancels. Returns the chosen paths (empty on cancel), or null when
    /// this platform has no dialog (then the caller opens the photo folder instead).
    /// </summary>
    public static class FileDialog
    {
        public static string[] OpenPhotos(string title = "Add photos")
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return WindowsOpen(title);
#elif UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
            return MacOpen(title);
#else
            return null;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner, hInstance;
            public string lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter, nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir, lpstrTitle;
            public int Flags;
            public short nFileOffset, nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData, lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved, FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetOpenFileNameW(ref OpenFileName ofn);

        [DllImport("user32.dll")]
        static extern IntPtr GetActiveWindow();

        const int OFN_EXPLORER = 0x80000, OFN_FILEMUSTEXIST = 0x1000, OFN_PATHMUSTEXIST = 0x800,
                  OFN_ALLOWMULTISELECT = 0x200, OFN_NOCHANGEDIR = 0x8;

        static string[] WindowsOpen(string title)
        {
            const int chars = 64 * 1024;
            IntPtr buf = Marshal.AllocHGlobal(chars * 2);
            try
            {
                Marshal.WriteInt16(buf, 0);
                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = GetActiveWindow(),
                    lpstrFilter = "Photos (*.jpg; *.jpeg; *.png)\0*.jpg;*.jpeg;*.png\0\0",
                    nFilterIndex = 1,
                    lpstrFile = buf,
                    nMaxFile = chars,
                    lpstrInitialDir = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    lpstrTitle = title,
                    Flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_ALLOWMULTISELECT | OFN_NOCHANGEDIR,
                };
                if (!GetOpenFileNameW(ref ofn)) return new string[0];   // cancelled

                // one file: "C:\dir\a.jpg\0\0"; several: "C:\dir\0a.jpg\0b.jpg\0\0"
                var parts = new List<string>();
                int offset = 0;
                while (true)
                {
                    string s = Marshal.PtrToStringUni(IntPtr.Add(buf, offset * 2));
                    if (string.IsNullOrEmpty(s)) break;
                    parts.Add(s);
                    offset += s.Length + 1;
                }
                if (parts.Count <= 1) return parts.ToArray();
                var files = new string[parts.Count - 1];
                for (int i = 1; i < parts.Count; i++) files[i - 1] = Path.Combine(parts[0], parts[i]);
                return files;
            }
            catch (Exception e) { Debug.LogWarning("PhotoMania: file dialog failed: " + e.Message); return null; }
            finally { Marshal.FreeHGlobal(buf); }
        }
#endif

#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
        static string[] MacOpen(string title)
        {
            string script =
                "set fs to choose file with prompt \"" + title.Replace("\"", "") + "\" of type {\"public.jpeg\", \"public.png\"} with multiple selections allowed\n" +
                "set out to \"\"\n" +
                "repeat with f in fs\n set out to out & POSIX path of f & linefeed\nend repeat\n" +
                "return out";
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("/usr/bin/osascript")
                {
                    UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true,
                    RedirectStandardError = true, CreateNoWindow = true,
                };
                using (var p = System.Diagnostics.Process.Start(psi))
                {
                    p.StandardInput.Write(script);
                    p.StandardInput.Close();
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit();
                    if (p.ExitCode != 0) return new string[0];   // cancelled
                    return output.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                }
            }
            catch (Exception e) { Debug.LogWarning("PhotoMania: file dialog failed: " + e.Message); return null; }
        }
#endif
    }
}
