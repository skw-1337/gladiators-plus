// Gladiators Plus - rapport pour signaler un probleme : un texte sur le PC du joueur, sans donnee personnelle. Rien n'est envoye.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GladiatorsPlus
{
    static class Rapport
    {
        public const string Page = "https://github.com/" + MiseAJour.DepotParDefaut + "/issues";

        /// <summary>Retire les chemins (seul le nom du fichier reste), le nom d'utilisateur, celui du PC et les numeros de serie.</summary>
        public static string Nettoyer(string t, string dossierJeu, string[] noms, string[] numeros)
        {
            foreach (var n in numeros.Where(x => !string.IsNullOrEmpty(x)))
            {
                var c = n.Where(char.IsLetterOrDigit).Select(x => Regex.Escape(x.ToString())).ToArray();   // avec ou sans tirets
                if (c.Length >= 4) t = Regex.Replace(t, string.Join(@"[\s\-_.]*", c), "<serial number>", RegexOptions.IgnoreCase);
            }
            if (!string.IsNullOrEmpty(dossierJeu)) t = Regex.Replace(t, Regex.Escape(dossierJeu.TrimEnd('\\')) + @"(?![^\\\s""'),;:])", "<game folder>", RegexOptions.IgnoreCase);
            t = Regex.Replace(t, @"(?:\b[A-Za-z]:|\\\\[^\\/:*?""<>|\r\n]+)[\\/](?:[^\\/:*?""<>|\r\n]+[\\/])+", @"<folder>\");
            t = Regex.Replace(t, @"\b[A-Za-z]:\\(?=[^\\/:*?""<>|\s])", @"<folder>\");
            foreach (var n in noms.Where(x => x != null && x.Length >= 2)) t = Regex.Replace(t, @"(?<![\p{L}\p{N}])" + Regex.Escape(n) + @"(?![\p{L}\p{N}])", "<name>", RegexOptions.IgnoreCase);
            return t;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Carte { public int Taille; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nom; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Texte; public int Etat; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Cle; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string appareil, uint n, ref Carte c, uint options);

        static string Cartes()
        {
            var l = new List<string>();
            for (uint i = 0; ; i++) { var c = new Carte { Taille = Marshal.SizeOf(typeof(Carte)) }; if (!EnumDisplayDevices(null, i, ref c, 0)) break; if ((c.Etat & 1) != 0) l.Add(c.Texte); }
            return string.Join(", ", l.Distinct().ToArray());
        }

        public static string Windows()
        {
            using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default)) using (var k = b.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                string nom = Convert.ToString(k.GetValue("ProductName")), n = Convert.ToString(k.GetValue("CurrentBuildNumber")); int v; int.TryParse(n, out v);
                if (v >= 22000) nom = nom.Replace("Windows 10", "Windows 11");   // Windows 11 garde l'ancien nom dans le registre
                return nom + " " + k.GetValue("DisplayVersion") + ", build " + n + "." + k.GetValue("UBR") + (Environment.Is64BitOperatingSystem ? ", 64-bit" : ", 32-bit");
            }
        }

        static string Ou(Func<string> f) { try { return f(); } catch (Exception x) { return "not readable (" + x.Message + ")"; } }

        /// <summary>Texte complet, deja nettoye.</summary>
        public static string Texte(Jeu j, Reglages r, EtatVersion v, IEnumerable<Constat> points)
        {
            var s = new StringBuilder(); Action<string, string> l = (a, b) => s.Append((a + ":").PadRight(18)).Append(b).Append("\r\n");
            s.Append("GLADIATORS PLUS REPORT\r\nNo personal data: folders, names and the serial number are removed. Nothing was sent.\r\n\r\n");
            l("Launcher", MiseAJour.VersionTexte); l("Date", DateTime.Now.ToString("yyyy-MM-dd HH:mm")); l("Windows", Ou(Windows)); l("Language", System.Globalization.CultureInfo.InstalledUICulture.Name);
            l("Graphics", Ou(Cartes)); l("Screens", Ou(() => string.Join(", ", System.Windows.Forms.Screen.AllScreens.Select(e => e.Bounds.Width + "x" + e.Bounds.Height).ToArray())));
            l("Game", v == null ? "?" : v.Titre); l("Program", Ou(j.ShaExe)); l("Game data", Ou(() => string.Join(", ", Directory.GetFiles(j.Dossier, "DataZPatch*.dat").Select(f => Path.GetFileName(f) + " (" + new FileInfo(f).Length + ")").ToArray())));
            foreach (var n in new[] { "D3D8.dll", "d3drm.dll" }) { string f = Path.Combine(j.Dossier, n); l(n, Ou(() => !File.Exists(f) ? "absent" : FileVersionInfo.GetVersionInfo(f).ProductName + " " + FileVersionInfo.GetVersionInfo(f).ProductVersion + ", " + new FileInfo(f).Length + " bytes")); }
            s.Append("\r\nCHECK\r\n"); foreach (var p in points) s.Append(p.Bon ? "[ok]      " : "[problem] ").Append(p.Nom).Append(": ").Append(p.Texte).Append("\r\n");
            s.Append("\r\nSETTINGS\r\n").Append(string.Join("\r\n", r.Lignes())).Append("\r\n\r\nLOG\r\n");
            s.Append(Ou(() => { string f = Path.Combine(j.Reserve, "log.txt"); if (!File.Exists(f)) return "none"; var t = File.ReadAllLines(f); return string.Join("\r\n", t.Skip(Math.Max(0, t.Length - 300)).ToArray()); })).Append("\r\n");
            return Nettoyer(s.ToString(), j.Dossier, new[] { Environment.UserName, Environment.MachineName, Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) }, Cd.Numeros(j.Reserve));
        }

        /// <summary>Enregistre le rapport et rend son chemin.</summary>
        public static string Enregistrer(Jeu j, string texte)
        {
            string d = j.Inscriptible ? Path.Combine(j.Reserve, "reports") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"GladiatorsPlus\reports");
            Directory.CreateDirectory(d); string f = Path.Combine(d, "report " + DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".txt");
            File.WriteAllText(f, texte, new UTF8Encoding(true)); return f;
        }
    }
}
