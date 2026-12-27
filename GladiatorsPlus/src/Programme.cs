// Gladiators Plus - point d'entree et journal.
using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace GladiatorsPlus
{
    static class Programme
    {
        public static readonly System.Globalization.CultureInfo Anglais = new System.Globalization.CultureInfo("en-US");

        [STAThread]
        static void Main(string[] args)
        {
            // messages .NET en anglais dans le journal, quelle que soit la langue de Windows
            System.Threading.Thread.CurrentThread.CurrentUICulture = Anglais;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dossier = Jeu.Trouver();
            if (dossier == null)
            {
                using (var d = new FolderBrowserDialog { Description = "Where is The Gladiators installed? Choose the folder that contains \"The Gladiators.exe\".", ShowNewFolderButton = false })
                {
                    if (d.ShowDialog() != DialogResult.OK) return;
                    dossier = d.SelectedPath;
                    if (!File.Exists(Path.Combine(dossier, Jeu.NomExe)))
                    {
                        MessageBox.Show("\"The Gladiators.exe\" is not in this folder.", "Gladiators Plus", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    Jeu.Retenir(dossier);
                }
            }
            var j = new Jeu(dossier);
            // /capture fichier.png [page] : enregistre le rendu du lanceur puis quitte
            int ic = Array.FindIndex(args, a => a.Equals("/capture", StringComparison.OrdinalIgnoreCase));
            bool direct = args.Any(a => a.Equals("/jouer", StringComparison.OrdinalIgnoreCase));
            var f = new Fenetre(j, direct);
            if (ic >= 0 && ic + 1 < args.Length)
            {
                int page = 0; if (ic + 2 < args.Length) int.TryParse(args[ic + 2], out page);
                f.Capturer(args[ic + 1], page);
                return;
            }
            Application.Run(f);
        }
    }

    /// <summary>Journal texte (fichier + abonnes de la fenetre).</summary>
    static class Journal
    {
        public static string Fichier;
        public static event Action<string> Ligne;
        static readonly object verrou = new object();

        public static void Ouvrir(string f)
        {
            Fichier = f;
            try { if (File.Exists(f) && new FileInfo(f).Length > 512 * 1024) File.Delete(f); } catch { }
        }

        public static void Note(string format, params object[] a)
        {
            string l = DateTime.Now.ToString("HH:mm:ss ") + (a.Length > 0 ? string.Format(format, a) : format);
            lock (verrou) { try { if (Fichier != null) File.AppendAllText(Fichier, l + "\r\n"); } catch { } }
            var h = Ligne; if (h != null) h(l);
        }
    }
}
