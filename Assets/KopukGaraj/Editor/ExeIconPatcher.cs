using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace KopukGaraj.EditorTools
{
    /// Derlemeden sonra oyun simgesini .exe dosyasına Windows kaynak API'siyle yazar.
    /// Unity'nin kendi simge yazma adımı bu makinede toplu derlemede çöktüğü için onun yerine kullanılır.
    public class ExeIconPatcher : IPostprocessBuildWithReport
    {
        const string IcoPath = "Assets/KopukGaraj/Branding/Ikon.ico";
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64 && report.summary.platform != BuildTarget.StandaloneWindows) return;
            string exe = report.summary.outputPath;
            if (!File.Exists(exe) || !File.Exists(IcoPath)) { Debug.LogWarning("Simge yazılmadı: exe ya da .ico yok"); return; }
            try { Patch(exe, File.ReadAllBytes(IcoPath)); Debug.Log("Simge exe dosyasına yazıldı: " + exe); }
            catch (Exception e) { Debug.LogWarning("Simge yazılamadı: " + e.Message); }
        }

        static readonly IntPtr RT_ICON = (IntPtr)3, RT_GROUP_ICON = (IntPtr)14;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr BeginUpdateResource(string file, bool deleteExisting);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateResource(IntPtr h, IntPtr type, IntPtr name, ushort lang, byte[] data, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool EndUpdateResource(IntPtr h, bool discard);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr LoadLibraryEx(string file, IntPtr reserved, uint flags);
        [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr h);
        delegate bool EnumNameProc(IntPtr module, IntPtr type, IntPtr name, IntPtr param);
        delegate bool EnumLangProc(IntPtr module, IntPtr type, IntPtr name, ushort lang, IntPtr param);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool EnumResourceNames(IntPtr module, IntPtr type, EnumNameProc cb, IntPtr param);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool EnumResourceLanguages(IntPtr module, IntPtr type, IntPtr name, EnumLangProc cb, IntPtr param);

        static bool IsInt(IntPtr p) => ((ulong)p.ToInt64() >> 16) == 0;

        /// Kaynak adı: sayı ya da metin
        struct ResName { public int id; public string str; public ushort lang; }

        static List<ResName> List(IntPtr module, IntPtr type)
        {
            var res = new List<ResName>();
            EnumResourceNames(module, type, (m, t, n, p) =>
            {
                var rn = IsInt(n) ? new ResName { id = n.ToInt32() } : new ResName { id = -1, str = Marshal.PtrToStringUni(n) };
                EnumResourceLanguages(m, t, n, (m2, t2, n2, lang, p2) => { var x = rn; x.lang = lang; res.Add(x); return true; }, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
            return res;
        }

        static bool Update(IntPtr h, IntPtr type, ResName n, byte[] data)
        {
            IntPtr name = n.id >= 0 ? (IntPtr)n.id : Marshal.StringToHGlobalUni(n.str);
            try { return UpdateResource(h, type, name, n.lang, data, data == null ? 0u : (uint)data.Length); }
            finally { if (n.id < 0) Marshal.FreeHGlobal(name); }
        }

        public static void Patch(string exe, byte[] ico)
        {
            // mevcut simge kaynaklarını bul
            var mod = LoadLibraryEx(exe, IntPtr.Zero, 0x2 | 0x20); // veri dosyası olarak
            if (mod == IntPtr.Zero) throw new Exception("exe açılamadı: " + Marshal.GetLastWin32Error());
            List<ResName> groups, icons;
            try { groups = List(mod, RT_GROUP_ICON); icons = List(mod, RT_ICON); }
            finally { FreeLibrary(mod); }
            ushort lang = groups.Count > 0 ? groups[0].lang : icons.Count > 0 ? icons[0].lang : (ushort)1033;
            var groupName = groups.Count > 0 ? groups[0] : new ResName { id = 1, lang = lang };
            groupName.lang = lang;

            // .ico dosyasını çöz
            int count = BitConverter.ToUInt16(ico, 4);
            var grp = new MemoryStream(); var w = new BinaryWriter(grp);
            w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)count);
            var images = new List<byte[]>();
            for (int i = 0; i < count; i++)
            {
                int e = 6 + i * 16;
                int bytes = BitConverter.ToInt32(ico, e + 8), offset = BitConverter.ToInt32(ico, e + 12);
                var img = new byte[bytes]; Array.Copy(ico, offset, img, 0, bytes); images.Add(img);
                w.Write(ico, e, 12);             // genişlik, yükseklik, renk, ayrılmış, düzlem, bit, bayt
                w.Write((ushort)(i + 1));        // simge kaynağı kimliği
            }
            w.Flush();

            var h = BeginUpdateResource(exe, false);
            if (h == IntPtr.Zero) throw new Exception("exe yazılamıyor: " + Marshal.GetLastWin32Error());
            bool ok = true;
            foreach (var g in groups) ok &= Update(h, RT_GROUP_ICON, g, null);
            foreach (var ic in icons) ok &= Update(h, RT_ICON, ic, null);
            for (int i = 0; i < images.Count; i++) ok &= Update(h, RT_ICON, new ResName { id = i + 1, lang = lang }, images[i]);
            ok &= Update(h, RT_GROUP_ICON, groupName, grp.ToArray());
            if (!EndUpdateResource(h, !ok) || !ok) throw new Exception("kaynak güncellenemedi: " + Marshal.GetLastWin32Error());
        }
    }
}
