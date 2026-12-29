// Gladiators Plus - ecran "installer depuis les CD" : images ou lecteur, dossier, numero de serie du joueur.
// Le numero est celui de la boite du joueur ; il est enregistre la ou le jeu le lit, et le jeu le controle lui-meme.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GladiatorsPlus
{
    static class Cd
    {
        const string Cle = @"Software\Eugen Systems\The Gladiators";
        static readonly string[] Extensions = { ".iso", ".ccd", ".cue", ".img", ".bin", ".mds", ".mdf" };

        public static bool NumeroEnregistre() { using (var k = Registry.CurrentUser.OpenSubKey(Cle)) return k != null && !string.IsNullOrEmpty(k.GetValue("RegNumber") as string); }
        static string Actuel { get { using (var k = Registry.CurrentUser.OpenSubKey(Cle)) return k == null ? null : k.GetValue("RegNumber") as string; } }
        static string Texte(string f) { return File.Exists(f) ? File.ReadAllText(f).Trim() : null; }
        static string Applique { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"GladiatorsPlus\numero.txt"); } }

        /// <summary>Toutes les editions lisent leur numero au meme endroit du registre : chaque dossier de jeu garde donc le sien, remis avant de jouer.
        /// Si le joueur a change le registre lui-meme depuis, c'est son nouveau numero qui est garde.</summary>
        public static void RemettreNumero(string reserve)
        {
            string f = Path.Combine(reserve, "numero.txt"), actuel = Actuel;
            string n = Retenu(Texte(f), actuel, Texte(Applique)); if (string.IsNullOrEmpty(n)) return;
            if (n != Texte(f)) File.WriteAllText(f, n);
            if (n != actuel) { using (var k = Registry.CurrentUser.CreateSubKey(Cle)) k.SetValue("RegNumber", n); Journal.Note("Serial number of this game put back in the registry"); }
            Directory.CreateDirectory(Path.GetDirectoryName(Applique)); File.WriteAllText(Applique, n);
        }
        public static string Retenu(string duJeu, string registre, string applique)
        {
            bool change = !string.IsNullOrEmpty(registre) && applique != null && registre != applique;
            return string.IsNullOrEmpty(duJeu) || change ? registre : duJeu;
        }

        static IEnumerable<string> Lecteurs() { return DriveInfo.GetDrives().Where(d => { try { return d.DriveType == DriveType.CDRom && d.IsReady; } catch { return false; } }).Select(d => d.Name); }

        /// <summary>Lecteur qui contient le CD 1, ou null.</summary>
        public static string LecteurCd1() { return Lecteurs().FirstOrDefault(l => EstCd1(l)); }

        public static bool EstCd1(string source) { try { using (var d = new Disque(source)) { var p = d.Programme(); return p != null && (d.Donnees() != null || new Table(p).Interne > 0); } } catch { return false; } }

        /// <summary>CD 2 range a cote du CD 1 : meme chemin, aux chiffres pres.</summary>
        public static string Deuxieme(string cd1)
        {
            try
            {
                if (Directory.Exists(cd1)) return Lecteurs().FirstOrDefault(l => l != cd1 && Suite(l));
                cd1 = Path.GetFullPath(cd1);
                Func<string, string> forme = s => Regex.Replace(s, @"\d", "#");
                string dossier = Path.GetDirectoryName(cd1), parent = Path.GetDirectoryName(dossier), aieul = parent == null ? null : Path.GetDirectoryName(parent);
                var dossiers = new List<string> { dossier };
                if (aieul != null) foreach (var p in Pareils(aieul, parent, forme)) dossiers.AddRange(Pareils(p, null, forme).Where(x => forme(x) == forme(dossier)));
                return dossiers.Distinct().SelectMany(d => Directory.GetFiles(d)).Where(f => f != cd1 && forme(f) == forme(cd1) && Extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).FirstOrDefault(Suite);
            }
            catch (UnauthorizedAccessException) { return null; }
            catch (IOException) { return null; }
        }
        static IEnumerable<string> Pareils(string d, string modele, Func<string, string> forme) { return Directory.GetDirectories(d).Where(x => modele == null || forme(x) == forme(modele)); }
        static bool Suite(string source) { try { using (var d = new Disque(source)) return d.Donnees() != null && d.Programme() == null; } catch { return false; } }

        public class Examen { public string Texte; public bool Bon; }

        /// <summary>Ouvre les CD et identifie le programme du jeu, en memoire : rien n'est execute ni installe.
        /// On ne peut pas savoir ainsi si le numero du joueur sera accepte : seul le jeu le dit, a son demarrage.</summary>
        public static Examen Examiner(string cd1, string cd2)
        {
            using (var a = new Disque(cd1)) using (var b = cd2 == null ? null : new Disque(cd2))
            {
                var prog = a.Programme(); if (prog == null) return new Examen { Texte = "This is not disc 1 of The Gladiators." };
                var t = new Table(prog); var un = t.Interne > 0 ? prog : a.Donnees(); if (un == null) return new Examen { Texte = "This is not disc 1 of The Gladiators." };
                var m = new MemoryStream(); t.Copier(t.Fichiers.First(e => e.Nom.Equals(Jeu.NomExe, StringComparison.OrdinalIgnoreCase)), new[] { un }, m);
                var r = Juger(m.ToArray());
                if (t.Fichiers.Max(e => e.Dernier) < 2) return r;
                if (b == null || b.Donnees() == null) { r.Bon = false; r.Texte += " Now choose disc 2."; return r; }
                // les petits fichiers du CD 2 ne sont lisibles que s'il va avec ce CD 1
                try { foreach (var e in t.Fichiers.Where(x => x.Premier == 2 && x.Taille < 4 << 20)) t.Copier(e, new[] { un, b.Donnees() }, Stream.Null); }
                catch (Exception x) { if (!(x is InvalidDataException || x is IOException)) throw; return new Examen { Texte = "Disc 2 does not go with this disc 1, or its image is damaged." }; }
                r.Texte += " Both discs match."; return r;
            }
        }

        public static Examen Juger(byte[] exe)
        {
            string sha; using (var h = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(h.ComputeHash(exe)).Replace("-", "");
            if (sha == Jeu.Sha100) return new Examen { Bon = true, Texte = "French edition 1.0: compatible, tested." };
            if (sha == Jeu.ShaRusse) return new Examen { Bon = true, Texte = "Russian edition 1.2: compatible, tested. Its serial number is on the disc." };
            if (sha == Jeu.ShaAnglais) return new Examen { Texte = "English edition: recognised, not seen running yet. It refuses some serial numbers: use the one from your English box." };
            if (sha == Jeu.ShaJaponais) return new Examen { Texte = "Japanese edition: recognised, not seen running yet. It needs the number on the back of its manual." };
            int p = exe.Length > 64 ? BitConverter.ToInt32(exe, 60) : 0;
            if (p <= 0 || p + 6 > exe.Length || exe[0] != 'M' || exe[1] != 'Z' || exe[p] != 'P' || exe[p + 1] != 'E' || BitConverter.ToUInt16(exe, p + 4) != 0x14C) return new Examen { Texte = "The game program on this disc is not a Windows program the launcher can start." };
            bool fenetre = System.Text.Encoding.ASCII.GetString(exe).Contains("TfmDelphiStartWindow");
            return new Examen { Texte = "Unknown edition: you can install it, but it was never tested. " + (fenetre ? "Its start window is one the launcher knows." : "Its program is packed, so only a start can tell.") };
        }

        /// <summary>Installe le jeu dans un dossier vide ou absent. cd2 vaut null pour une edition sur un seul CD.</summary>
        public static void Installer(string cd1, string cd2, string cible, string numero, Action<int> avance, bool exiger = false)
        {
            cible = Path.GetFullPath(cible).TrimEnd('\\'); string temp = cible + ".gladiators-plus-install";
            if (Directory.Exists(cible) && Directory.EnumerateFileSystemEntries(cible).Any()) throw new InvalidOperationException("\"" + cible + "\" already exists and is not empty.");
            using (var a = new Disque(cd1)) using (var b = cd2 == null ? null : new Disque(cd2))
            {
                var prog = a.Programme(); if (prog == null) throw new InvalidOperationException("This is not disc 1 of The Gladiators.");
                var t = new Table(prog); var un = t.Interne > 0 ? prog : a.Donnees(); if (un == null) throw new InvalidOperationException("This is not disc 1 of The Gladiators.");
                if (string.IsNullOrWhiteSpace(numero)) numero = t.Numero ?? Actuel;
                if (exiger && string.IsNullOrWhiteSpace(numero)) throw new InvalidOperationException("Type the serial number printed on your box.");
                int n = t.Fichiers.Max(e => e.Dernier);
                if (n > 2) throw new NotSupportedException("This edition has more than two discs. Install it with its own installer.");
                if (n == 2 && (b == null || b.Donnees() == null)) throw new InvalidOperationException("Choose disc 2 as well.");
                if (new DriveInfo(Path.GetPathRoot(cible)).AvailableFreeSpace < t.Fichiers.Sum(e => e.Taille) + (64L << 20)) throw new InvalidOperationException("Not enough free space on this drive.");
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
                try { Directory.CreateDirectory(temp); }
                catch (UnauthorizedAccessException) { throw new InvalidOperationException("Windows does not allow writing in \"" + Path.GetDirectoryName(cible) + "\". Choose another place, for example C:\\Games."); }
                try
                {
                    t.Extraire(n == 2 ? new[] { un, b.Donnees() } : new[] { un }, temp, avance);
                    Directory.CreateDirectory(Path.Combine(temp, "_GladiatorsPlus"));
                    File.WriteAllText(Path.Combine(temp, @"_GladiatorsPlus\disque.txt"), n == 2 ? cd2 : cd1);
                    if (exiger) File.WriteAllText(Path.Combine(temp, @"_GladiatorsPlus\numero.txt"), numero.Trim().ToUpperInvariant());
                    if (Directory.Exists(cible)) Directory.Delete(cible);   // vide, verifie plus haut
                    Directory.Move(temp, cible);
                }
                catch { try { Directory.Delete(temp, true); } catch { } throw; }
            }
        }

        /// <summary>Le jeu demande son dernier CD. S'il manque et que le jeu a ete installe depuis une image .iso, Windows sait la monter.</summary>
        public static void Presenter(string reserve)
        {
            if (DisquePresent()) return;
            string f = Path.Combine(reserve, "disque.txt"), image = File.Exists(f) ? File.ReadAllText(f).Trim() : null;
            if (image == null || !image.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) || !File.Exists(image)) { Journal.Note("Game disc not found in a drive: insert or mount the last CD if the game asks for it"); return; }
            int err = ImageIso.Monter(image);
            if (err != 0) { Journal.Note("Game disc could not be mounted: {0} ({1})", image, new System.ComponentModel.Win32Exception(err).Message); return; }
            Journal.Note("Game disc mounted: {0}", image);
            for (int n = 0; n < 50 && !DisquePresent(); n++) Thread.Sleep(100);   // Windows attribue la lettre du lecteur juste apres
        }
        static bool DisquePresent() { return Lecteurs().Any(l => { try { return Directory.GetFiles(l, "TheGladiators*.zog").Length > 0; } catch { return false; } }); }
    }

    class Installation : Form
    {
        /// <summary>Bouton de metal, comme ceux du menu.</summary>
        class Plaque : Control
        {
            readonly float k; bool vif;
            public Plaque(float k) { this.k = k; SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.Selectable, true); Cursor = Cursors.Hand; BackColor = Fond; }
            protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); vif = true; Invalidate(); }
            protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); vif = false; Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
            protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.ScaleTransform(k, k); g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                float w = Width / k, h = Height / k;
                Dessin.Metal(g, new RectangleF(5, 5, w - 14, h - 14), 11, (vif || Focused) && Enabled, !Enabled);
                using (var f = Dessin.Gros(19)) Dessin.Ecrire(g, Text, f, Dessin.Noir, new RectangleF(5, 4, w - 14, h - 14), StringAlignment.Center, StringAlignment.Center);
            }
        }

        static readonly Color Fond = Color.FromArgb(14, 16, 20);
        readonly float k; readonly TextBox cd1, cd2, ou, numero; readonly Label etat; readonly List<Control> actifs = new List<Control>(); bool occupe;
        /// <summary>Dossier du jeu installe ou designe, si le dialogue rend OK.</summary>
        public string Dossier { get; private set; }

        /// <param name="aucunJeu">Vrai au premier demarrage, quand aucun jeu n'est trouve : propose aussi de montrer son dossier.</param>
        public Installation(bool aucunJeu)
        {
            using (var g = CreateGraphics()) k = Math.Min(g.DpiX / 96f, Screen.PrimaryScreen.WorkingArea.Height / 560f);
            Text = "Gladiators Plus"; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Fond;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ClientSize = new Size((int)(720 * k), (int)(470 * k));
            Texte("INSTALL FROM CD", 24, 14, 660, 34, true, 26, Dessin.Cyan);
            Texte("From the discs or their images (.iso, .ccd, .cue, .img, .bin, .mds). The game files are copied and checked; nothing from the disc is run.", 26, 50, 660, 38, false, 13.5f, Dessin.Clair);
            cd1 = Champ("Disc 1", 96); Bouton("BROWSE", 572, 110, 128, () => Parcourir(cd1));
            cd2 = Champ("Disc 2 (leave empty if your edition has one disc)", 156); Bouton("BROWSE", 572, 170, 128, () => Parcourir(cd2));
            ou = Champ("Install in", 216); Bouton("CHANGE", 572, 230, 128, ChoisirDossier);
            numero = Champ(Cd.NumeroEnregistre() ? "Serial number: one is saved on this PC. Leave empty to keep it" : "Serial number, as printed on your box", 276);
            Texte("The game checks this number when it starts. The Russian disc has its own: leave this empty.", 26, 330, 660, 20, false, 12.5f, Dessin.Gris);
            etat = Texte("", 26, 352, 660, 40, false, 14, Dessin.Clair);
            Bouton("INSTALL", 24, 400, 134, Installer); Bouton("CHECK CD", 160, 400, 134, () => Verifier(false));
            if (aucunJeu) Bouton("IT IS ALREADY INSTALLED", 298, 400, 256, Montrer);
            Bouton(aucunJeu ? "EXIT" : "CANCEL", 572, 400, 128, Close);
            ou.Text = Jeu.Destination(Path.GetPathRoot(Environment.SystemDirectory));
            string l = Cd.LecteurCd1(); if (l != null) { cd1.Text = l; cd2.Text = Cd.Deuxieme(l) ?? ""; }
            Dire(aucunJeu ? "The Gladiators was not found on this PC." : "", Dessin.Or);
        }

        int E(float v) { return (int)(v * k); }
        Label Texte(string t, int x, int y, int w, int h, bool gros, float taille, Color c)
        {
            var l = new Label { Text = t, ForeColor = c, BackColor = Fond, Font = gros ? Dessin.Gros(taille * k) : Dessin.Texte(taille * k), UseMnemonic = false };
            l.SetBounds(E(x), E(y), E(w), E(h)); Controls.Add(l); return l;
        }
        TextBox Champ(string t, int y)
        {
            Texte(t, 26, y, 540, 20, false, 13.5f, Dessin.Clair);
            var b = new TextBox { BackColor = Color.FromArgb(34, 38, 45), ForeColor = Dessin.Clair, BorderStyle = BorderStyle.FixedSingle, Font = Dessin.Texte(15 * k) };
            b.SetBounds(E(28), E(y + 21), E(534), E(26)); Controls.Add(b); actifs.Add(b); return b;
        }
        void Bouton(string t, int x, int y, int w, Action a)
        {
            var b = new Plaque(k) { Text = t }; b.SetBounds(E(x), E(y), E(w), E(48)); b.Click += (s, e) => { if (!occupe) a(); }; Controls.Add(b); actifs.Add(b);
        }
        void Dire(string t, Color c) { etat.Text = t; etat.ForeColor = c; }

        void Parcourir(TextBox b)
        {
            using (var d = new OpenFileDialog { Title = b == cd1 ? "Disc 1 of The Gladiators" : "Disc 2 of The Gladiators", Filter = "CD images|*.iso;*.ccd;*.cue;*.img;*.bin;*.mds;*.mdf|All files|*.*" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                b.Text = d.FileName;
                if (b == cd1) { string s = Cd.Deuxieme(d.FileName); if (s != null) cd2.Text = s; }
            }
            Verifier(true);
        }

        /// <summary>Dit si l'edition est connue et compatible, sans rien installer ni executer.</summary>
        void Verifier(bool auto)
        {
            string a = cd1.Text.Trim().Trim('"'), b = cd2.Text.Trim().Trim('"');
            if (a == "") { if (!auto) Dire("Choose disc 1 first.", Dessin.Or); return; }
            Cd.Examen x = null;
            Travail("Checking the disc…", () => x = Cd.Examiner(a, b == "" ? null : b), () => Dire(x.Texte, x.Bon ? Dessin.Cyan : Dessin.Or));
        }

        void ChoisirDossier()
        {
            using (var d = new FolderBrowserDialog { Description = "Choose a place outside Program Files. A folder named \"The Gladiators\" is created there." })
                if (d.ShowDialog(this) == DialogResult.OK) ou.Text = Path.Combine(d.SelectedPath, "The Gladiators");
        }

        void Montrer()
        {
            using (var d = new FolderBrowserDialog { Description = "Choose the folder that contains \"The Gladiators.exe\".", ShowNewFolderButton = false })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!File.Exists(Path.Combine(d.SelectedPath, Jeu.NomExe))) { Dire("\"The Gladiators.exe\" is not in this folder.", Dessin.Or); return; }
                Dossier = d.SelectedPath; DialogResult = DialogResult.OK;
            }
        }

        void Installer()
        {
            string a = cd1.Text.Trim().Trim('"'), b = cd2.Text.Trim().Trim('"'), c = ou.Text.Trim(), n = numero.Text.Trim();
            if (a == "") { Dire("Choose disc 1 first.", Dessin.Or); return; }
            int der = -1;
            Travail("Reading the disc…", () => Cd.Installer(a, b == "" ? null : b, c, n, p => { if (p != der) { der = p; BeginInvoke((Action)(() => Dire("Installing: " + p + " %", Dessin.Clair))); } }, true),
                () => { Dossier = Path.GetFullPath(c); DialogResult = DialogResult.OK; });
        }

        void Travail(string debut, Action a, Action fin)
        {
            occupe = true; foreach (var x in actifs) x.Enabled = false; Dire(debut, Dessin.Clair);
            new Thread(() =>
            {
                Thread.CurrentThread.CurrentUICulture = Programme.Anglais; Exception err = null;
                try { a(); } catch (Exception x) { err = x; }
                BeginInvoke((Action)(() => { occupe = false; foreach (var x in actifs) x.Enabled = true; if (err != null) Dire(err.Message, Dessin.Or); else fin(); }));
            }) { IsBackground = true }.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e) { if (occupe && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; base.OnFormClosing(e); }
        protected override bool ProcessCmdKey(ref Message m, Keys t) { if (t == Keys.Escape) { Close(); return true; } return base.ProcessCmdKey(ref m, t); }
    }
}
