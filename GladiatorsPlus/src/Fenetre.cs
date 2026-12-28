// Gladiators Plus - fenetre principale : un menu comme celui du jeu. Les quatre premiers boutons lancent directement un mode.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GladiatorsPlus
{
    class Fenetre : Form
    {
        const int L = 1000, H = 620;
        enum Vue { Accueil, Reglages, Fichiers, Correctifs, Versions }

        /// <summary>Zone cliquable, en coordonnees logiques (1000 x 620).</summary>
        class Zone { public RectangleF R; public Action Clic, Retour; public Action<Graphics, bool> Dessin; public bool Active = true; }

        class Option { public string Nom, Aide; public string[] Cles, Textes; public Func<string> Lire; public Action<string> Ecrire; }

        Jeu jeu; Reglages r; readonly bool direct; readonly float k;
        readonly List<Zone> zones = new List<Zone>(); readonly Option[] affichage, correctifs;
        Option[] Options { get { return vue == Vue.Reglages ? affichage : vue == Vue.Correctifs ? correctifs : new Option[0]; } }
        readonly TextBox journal = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, Visible = false, TabStop = false };
        int survol = -1; Vue vue; bool occupe; EtatVersion version; string statut = ""; Color couleur = Dessin.Gris;
        MiseAJour.Resultat maj = new MiseAJour.Resultat { Etat = MiseAJour.Etat.Desactivee }; RectangleF zoneMaj; bool surMaj;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        public Fenetre(Jeu j, bool direct)
        {
            jeu = j; this.direct = direct; r = Reglages.Charger(jeu.FichierReglages);
            using (var g = CreateGraphics()) k = Math.Min(g.DpiX / 96f, Math.Min(Screen.PrimaryScreen.WorkingArea.Width / (float)L, Screen.PrimaryScreen.WorkingArea.Height / (float)H));
            Text = "Gladiators Plus"; AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)(L * k), (int)(H * k)); BackColor = Dessin.Noir; KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            using (var p = new GraphicsPath()) { p.AddPolygon(Dessin.Plaque(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 34 * k)); Region = new Region(p); }

            affichage = new[]
            {
                Choix("SCREEN", "Borderless keeps Alt+Tab instant.", () => r.Affichage, v => r.Affichage = v, "bordure", "Borderless full screen", "exclusif", "Exclusive full screen", "fenetre", "Window"),
                Choix("RENDERING", "How finely each frame is drawn, whatever the game's resolution.", () => r.Rendu, v => r.Rendu = v, "unforced", "Game resolution", "2x", "2x game resolution", "3x", "3x game resolution", "max", "Full screen detail"),
                Choix("ANTIALIASING", "Smooths jagged edges.", () => r.Antialiasing, v => r.Antialiasing = v, "off", "Off", "2x", "2x", "4x", "4x", "8x", "8x"),
                Choix("TEXTURES", "Keeps the ground sharp in the distance.", () => r.Anisotrope.ToString(), v => r.Anisotrope = int.Parse(v), "1", "Game default", "4", "4x anisotropic", "8", "8x anisotropic", "16", "16x anisotropic"),
                Choix("FRAME LIMIT", "60 is the safe choice for a 2002 game.", () => r.FpsMax.ToString(), v => r.FpsMax = int.Parse(v), "30", "30 FPS", "60", "60 FPS", "120", "120 FPS", "0", "None"),
                Choix("V-SYNC", "Not needed in borderless mode, and it delays the mouse a little. Prevents torn frames in exclusive full screen.", () => r.VSync ? "1" : "0", v => r.VSync = v == "1", "0", "Off", "1", "On"),
                Choix("INTRO", "The opening movie of the game.", () => r.PasserIntro ? "1" : "0", v => r.PasserIntro = v == "1", "0", "Play it", "1", "Skip it"),
                Choix("UPDATES", "Looks for a new Gladiators Plus on GitHub at start.", () => r.VerifierMaj ? "1" : "0", v => r.VerifierMaj = v == "1", "0", "Do not check", "1", "Check at start"),
            };
            correctifs = new[]
            {
                Choix("RANDOM CRASH", "Without it, about 1 start in 6 crashes: the game gives back memory it still uses.", () => r.CorrectifMemoire ? "1" : "0", v => r.CorrectifMemoire = v == "1", "0", "Off", "1", "Fixed"),
                Choix("BLACK SCREEN", "Without it, the screen can stay black for 15 seconds or more after you choose a mode.", () => r.CorrectifEcranNoir ? "1" : "0", v => r.CorrectifEcranNoir = v == "1", "0", "Off", "1", "Fixed"),
                Choix("SQUARE CURSOR", "Without it, the game draws a glow around the pointer, cut into a square.", () => r.CurseurNet ? "1" : "0", v => r.CurseurNet = v == "1", "0", "Off", "1", "Fixed"),
            };

            journal.BackColor = Color.FromArgb(14, 16, 20); journal.ForeColor = Color.FromArgb(190, 196, 206); journal.Font = new Font("Consolas", 12 * k, GraphicsUnit.Pixel);
            journal.SetBounds((int)(52 * k), (int)(376 * k), (int)(516 * k), (int)(150 * k)); Controls.Add(journal);
            if (Journal.Fichier != null && File.Exists(Journal.Fichier)) try { journal.Lines = File.ReadAllLines(Journal.Fichier).Reverse().Take(200).Reverse().ToArray(); } catch { }
            Journal.Ligne += l => SurFenetre(() => journal.AppendText((journal.TextLength > 0 && !journal.Text.EndsWith("\n") ? "\r\n" : "") + l + "\r\n"));
            Actualiser();
        }

        static Option Choix(string nom, string aide, Func<string> lire, Action<string> ecrire, params string[] v)
        {
            return new Option { Nom = nom, Aide = aide, Lire = lire, Ecrire = ecrire, Cles = v.Where((x, i) => i % 2 == 0).ToArray(), Textes = v.Where((x, i) => i % 2 == 1).ToArray() };
        }

        // ------------------------------------------------------------------ zones

        void Bouton(float x, float y, float w, float h, string titre, string aide, bool actif, bool allume, Action clic)
        {
            var z = new Zone { R = new RectangleF(x, y, w, h), Clic = clic, Active = actif };
            z.Dessin = (g, vif) =>
            {
                Dessin.Metal(g, z.R, 14, vif || allume, !actif);
                Color c = actif ? Dessin.Noir : Color.FromArgb(24, 26, 30);
                using (var f = Dessin.Gros(aide == null ? 21 : 24)) Dessin.Ecrire(g, titre, f, c, new RectangleF(x + 6, y + (aide == null ? 1 : 4), w - 12, aide == null ? h : 32), StringAlignment.Center, StringAlignment.Center);
                if (aide != null) using (var f = Dessin.Texte(12.5f)) Dessin.Ecrire(g, aide, f, c, new RectangleF(x + 6, y + 35, w - 12, 20), StringAlignment.Center);
            };
            zones.Add(z);
        }

        void Lien(string t, bool actif, Action clic)
        {
            var z = new Zone { R = new RectangleF(390, 516, 164, 22), Clic = clic, Active = actif };
            z.Dessin = (g, vif) => { using (var f = Dessin.Texte(12.5f)) Dessin.Ecrire(g, t, f, vif ? Color.FromArgb(0, 110, 122) : Color.FromArgb(60, 64, 72), z.R, StringAlignment.Center, StringAlignment.Center); };
            zones.Add(z);
        }

        void Construire()
        {
            zones.Clear();
            bool pret = jeu.Inscriptible && !occupe;
            Bouton(620, 96, 270, 62, "SINGLE PLAYER", "Campaigns and missions", pret, false, () => Jouer("solo"));
            Bouton(662, 170, 290, 62, "LOCAL NETWORK", "Host or join on your network", pret, false, () => Jouer("reseau"));
            Bouton(662, 244, 290, 62, "INTERNET", "The game's own online menu", pret, false, () => Jouer("internet"));
            Bouton(662, 318, 290, 62, "GAME OPTIONS", "Original window: video, sound", pret, false, () => Jouer("menu"));
            Bouton(662, 408, 140, 40, "FIXES", null, true, vue == Vue.Correctifs, () => Aller(vue == Vue.Correctifs ? Vue.Accueil : Vue.Correctifs));
            Bouton(812, 408, 140, 40, "DISPLAY", null, true, vue == Vue.Reglages, () => Aller(vue == Vue.Reglages ? Vue.Accueil : Vue.Reglages));
            Bouton(662, 460, 290, 40, "FILES AND LOG", null, true, vue == Vue.Fichiers, () => Aller(vue == Vue.Fichiers ? Vue.Accueil : Vue.Fichiers));
            Bouton(620, 512, 170, 40, "INSTALL FROM CD", null, !occupe, false, InstallerJeu);
            Bouton(800, 512, 90, 40, "EXIT", null, true, false, Close);

            if (vue == Vue.Accueil && !jeu.Inscriptible) 
            {
                Bouton(376, 468, 186, 40, "COPY THE GAME", null, !occupe, false, () => Copier(Jeu.Destination(Path.GetPathRoot(Environment.SystemDirectory))));
                Lien("or choose another folder", !occupe, ChoisirDossier);
            }
            else if (vue == Vue.Accueil && version != null)
            {
                if (version.Action == Action12.Revenir) Bouton(376, 468, 186, 40, version.Secours.Version != null ? "BACK TO " + version.Secours.Version : "GO BACK", null, pret, false, () => Passer(version.Secours));
                if (version.Action == Action12.Reparer) Bouton(376, 468, 186, 40, "REPAIR", null, pret, false, () => Changer(() => jeu.Reparer(), "Done: the 1.2 file is set aside. You can play."));
                if (version.Choix.Count > 1) Lien("change version", pret, () => Aller(Vue.Versions));
            }
            if (vue == Vue.Versions)
                for (int i = 0; i < Math.Min(6, version.Choix.Count); i++)
                {
                    var c = version.Choix[i];
                    if (!c.Actuel) Bouton(424, 262 + i * 44, 140, 34, "USE", null, pret, false, () => Passer(c));
                }
            var liste = Options; int haut = vue == Vue.Correctifs ? 304 : 214;
                for (int i = 0; i < liste.Length; i++)
                {
                    var o = liste[i]; var z = new Zone { R = new RectangleF(48, haut + i * 35, 524, 33) };
                    Action<int> tourner = d =>
                    {
                        int n = o.Cles.Length, a = Array.IndexOf(o.Cles, o.Lire());
                        o.Ecrire(o.Cles[((a < 0 ? 0 : a) + d + n) % n]);
                        if (jeu.Inscriptible) try { r.Enregistrer(jeu.FichierReglages); } catch (Exception x) { Erreur(x); }
                        Invalidate();
                    };
                    z.Clic = () => tourner(1); z.Retour = () => tourner(-1);
                    z.Dessin = (g, vif) =>
                    {
                        var q = z.R;
                        if (vif) { using (var b = new SolidBrush(Color.FromArgb(46, Dessin.Cyan))) g.FillRectangle(b, q); using (var b = new SolidBrush(Dessin.Cyan)) g.FillRectangle(b, q.X, q.Y, 4, q.Height); }
                        int a = Math.Max(0, Array.IndexOf(o.Cles, o.Lire()));
                        using (var f = Dessin.Gros(18)) Dessin.Ecrire(g, o.Nom, f, vif ? Color.White : Dessin.Clair, new RectangleF(q.X + 14, q.Y, 200, q.Height), StringAlignment.Near, StringAlignment.Center);
                        using (var f = Dessin.Texte(15)) Dessin.Ecrire(g, o.Textes[a], f, vif ? Dessin.Cyan : Dessin.Clair, new RectangleF(q.X + 250, q.Y, 240, q.Height), StringAlignment.Center, StringAlignment.Center);
                        using (var b = new SolidBrush(vif ? Dessin.Cyan : Dessin.Gris))
                        {
                            float m = q.Y + q.Height / 2;
                            g.FillPolygon(b, Dessin.P(q.X + 232, m, q.X + 244, m - 8, q.X + 244, m + 8)); g.FillPolygon(b, Dessin.P(q.X + 508, m, q.X + 496, m - 8, q.X + 496, m + 8));
                        }
                    };
                    zones.Add(z);
                }
            if (vue == Vue.Fichiers)
            {
                Bouton(228, 318, 164, 40, "CHANGE FOLDER", null, !occupe, false, ChangerJeu);
                Bouton(52, 318, 164, 40, "OPEN FOLDER", null, true, false, () => Process.Start("explorer.exe", "\"" + jeu.Dossier + "\""));
                Bouton(404, 318, 164, 40, "REMOVE FILES", null, pret, false, () =>
                {
                    try { jeu.Restaurer(); Dire("Removed. They come back at the next launch from here.", Dessin.Clair); } catch (Exception x) { Erreur(x); }
                });
            }
            if (survol >= zones.Count) survol = -1;
            journal.Visible = vue == Vue.Fichiers;
            Invalidate();
        }

        void Aller(Vue v) { vue = v; Construire(); }

        // ------------------------------------------------------------------ dessin

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.ScaleTransform(k, k); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
            Dessin.Fond(g, L, H);
            // rail de metal derriere les boutons, comme dans le menu du jeu
            using (var b = new SolidBrush(Dessin.Ombre)) g.FillPolygon(b, Dessin.P(596, 72, 930, 72, 930, 88, 612, 88, 612, 560, 930, 560, 930, 576, 596, 576));
            using (var p = new Pen(Dessin.Noir, 2)) g.DrawLine(p, 604, 80, 604, 568);

            if (vue == Vue.Accueil) { Dessin.Casque(g, 192, 170, 0.76f); Version(g); }
            else
            {
                var q = new RectangleF(36, 168, 548, 374);
                using (var b = new SolidBrush(Color.FromArgb(226, 14, 16, 20))) g.FillPolygon(b, Dessin.Plaque(q, 18));
                using (var p = new Pen(Dessin.Ombre, 3)) g.DrawPolygon(p, Dessin.Plaque(q, 18));
                using (var f = Dessin.Gros(24)) Dessin.Ecrire(g, vue == Vue.Reglages ? "DISPLAY" : vue == Vue.Correctifs ? "UNOFFICIAL PATCH" : vue == Vue.Versions ? "VERSIONS" : "FILES AND LOG", f, Dessin.Cyan, new RectangleF(60, 178, 400, 34));
                if (vue == Vue.Correctifs) using (var f = Dessin.Texte(13.5f))
                {
                    Dessin.Ecrire(g, "For every version of the game: 1.0, 1.1 and 1.2. The fixes work in memory: no original game file is changed, and each one can be turned off here. Changes apply at the next start of the game.", f, Dessin.Clair, new RectangleF(60, 216, 500, 78));
                    Dessin.Ecrire(g, "Always on: the missing d3drm.dll. Without it, the game cannot start.\nNot included: the multiplayer additions of the official 1.2.", f, Dessin.Gris, new RectangleF(60, 428, 500, 60));
                }
                if (vue == Vue.Versions)
                {
                    using (var f = Dessin.Texte(13.5f)) Dessin.Ecrire(g, "Each version seen here is saved. Changing deletes nothing. A save made during a mission may only load in the version that made it.", f, Dessin.Clair, new RectangleF(60, 214, 500, 44));
                    for (int i = 0; i < Math.Min(6, version.Choix.Count); i++)
                    {
                        var ev = version.Choix[i]; float y = 262 + i * 44;
                        using (var f = Dessin.Gros(19)) Dessin.Ecrire(g, (ev.Version != null ? "VERSION " : "") + ev.Nom.ToUpperInvariant(), f, ev.Actuel ? Dessin.Cyan : Dessin.Clair, new RectangleF(60, y - 3, 350, 24));
                        using (var f = Dessin.Texte(12.5f)) Dessin.Ecrire(g, (ev.Actuel ? "In use. " : "") + (ev.Marche > 0 ? "Started on this PC." : ev.Marche < 0 ? "Did not start on this PC." : "Not tried yet."), f, ev.Marche < 0 ? Dessin.Or : Dessin.Gris, new RectangleF(60, y + 19, 350, 18));
                    }
                }
                if (vue == Vue.Fichiers) using (var f = Dessin.Texte(13.5f))
                    Dessin.Ecrire(g, "d3drm.dll: no longer part of Windows, the game crashes without it. This replacement also prevents a random crash and a long black screen at start.\nD3D8.dll, dgVoodoo.conf: Direct3D 8 drawn with Direct3D 11.\nNo original game file is changed.", f, Dessin.Clair, new RectangleF(52, 216, 516, 98));
            }
            Dessin.Logo(g, 44, 34);
            for (int i = 0; i < zones.Count; i++) if (i != survol) zones[i].Dessin(g, false);
            if (survol >= 0) zones[survol].Dessin(g, zones[survol].Active);

            string bas = statut; Color c = couleur; int o = survol - (zones.Count - Options.Length);
            if (Options.Length > 0 && o >= 0) { bas = Options[o].Aide; c = Dessin.Clair; }
            using (var f = Dessin.Texte(14)) Dessin.Ecrire(g, bas, f, c, new RectangleF(44, 554, 540, 44), StringAlignment.Near, StringAlignment.Center);
            Indicateur(g);
            using (var p = new Pen(Dessin.Ombre, 4)) g.DrawPolygon(p, Dessin.Plaque(new RectangleF(1, 1, L - 2, H - 2), 34));
        }

        void Version(Graphics g)
        {
            var q = new RectangleF(44, 456, 534, 90);
            Dessin.Metal(g, q, 18, false, false);
            using (var b = new SolidBrush(version.Niveau == Niveau.Bon ? Color.FromArgb(0, 150, 160) : version.Niveau == Niveau.Conseil ? Color.FromArgb(214, 130, 0) : Dessin.Ombre)) g.FillRectangle(b, q.X + 20, q.Y + 10, 8, 22);
            using (var f = Dessin.Gros(22)) Dessin.Ecrire(g, version.Titre.ToUpperInvariant() + (version.Action == Action12.Aucune && !version.Titre.EndsWith("did not start") && jeu.Inscriptible && (r.CorrectifMemoire || r.CorrectifEcranNoir || r.CurseurNet) ? " + UNOFFICIAL PATCH" : ""), f, Dessin.Noir, new RectangleF(q.X + 34, q.Y + 5, 490, 32), StringAlignment.Near, StringAlignment.Near, true);
            bool etroit = !jeu.Inscriptible || version.Action != Action12.Aucune || version.Choix.Count > 1;
            string t = jeu.Inscriptible ? version.Conseil : "Windows blocks saving in Program Files. One click copies the game to " + Jeu.Destination(Path.GetPathRoot(Environment.SystemDirectory)) + " and you can play.";
            using (var f = Dessin.Texte(13.5f)) Dessin.Ecrire(g, t, f, Color.FromArgb(24, 26, 30), new RectangleF(q.X + 18, q.Y + 34, etroit ? (jeu.Inscriptible && version.Action == Action12.Aucune ? 330 : 306) : 500, 56));
        }

        /// <summary>Lanceur a jour ou non : pastille (verte, orange, grise) et texte, cliquable sauf si tout est bon.</summary>
        void Indicateur(Graphics g)
        {
            string t = MiseAJour.Annonce(maj); bool dispo = maj.Etat == MiseAJour.Etat.Disponible;
            var pastille = dispo ? Dessin.Or : maj.Etat == MiseAJour.Etat.AJour ? Color.FromArgb(70, 210, 110) : Dessin.Gris;
            using (var f = Dessin.Texte(12.5f))
            {
                float w = g.MeasureString(t, f).Width; zoneMaj = new RectangleF(948 - w - 14, 582, w + 14, 22);
                Dessin.Ecrire(g, t, f, dispo ? Dessin.Or : surMaj ? Dessin.Clair : Dessin.Gris, new RectangleF(948 - w - 4, 584, w + 4, 20), StringAlignment.Far);
            }
            using (var b = new SolidBrush(pastille)) g.FillEllipse(b, zoneMaj.X - 2, zoneMaj.Y + 7, 9, 9);
        }
        bool MajCliquable { get { return maj.Etat != MiseAJour.Etat.Verification && maj.Etat != MiseAJour.Etat.AJour; } }

        void VerifierMaj()
        {
            maj = new MiseAJour.Resultat { Etat = MiseAJour.Etat.Verification }; Invalidate();
            MiseAJour.Verifier(null, m => { if (IsDisposed) return; maj = m; Journal.Note("Updates: {0}{1}", MiseAJour.Annonce(m).Replace(" - click to retry", "").Replace(" - click to open the page", ""), m.Etat == MiseAJour.Etat.Impossible ? " [" + m.Detail + "]" : ""); Invalidate(); });
        }

        // ------------------------------------------------------------------ souris et clavier

        int Sous(Point p) { var q = new PointF(p.X / k, p.Y / k); return zones.FindIndex(z => z.R.Contains(q)); }
        void Survoler(int i) { if (i == survol) return; survol = i; Cursor = i >= 0 && zones[i].Active ? Cursors.Hand : Cursors.Default; Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); int i = Sous(e.Location); Survoler(i);
            bool s = i < 0 && MajCliquable && zoneMaj.Contains(e.X / k, e.Y / k);
            if (s != surMaj) { surMaj = s; if (i < 0) Cursor = s ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Survoler(-1); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int i = Sous(e.Location);
            if (i >= 0)
            {
                var z = zones[i]; if (!z.Active) return;
                bool gauche = z.Retour != null && e.X / k < z.R.X + 370 && e.X / k > z.R.X + 220;
                if (e.Button == MouseButtons.Right || gauche) { if (z.Retour != null) z.Retour(); } else if (e.Button == MouseButtons.Left) z.Clic();
            }
            else if (MajCliquable && zoneMaj.Contains(e.X / k, e.Y / k)) { if (maj.Etat == MiseAJour.Etat.Disponible) Process.Start(maj.Page); else VerifierMaj(); }
            else if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }   // deplace la fenetre
        }

        protected override bool ProcessCmdKey(ref Message m, Keys t)
        {
            if (t == Keys.Escape) { if (vue == Vue.Accueil) Close(); else Aller(Vue.Accueil); return true; }
            if (t == Keys.Down || t == Keys.Up || t == Keys.Tab)
            {
                int d = t == Keys.Up ? -1 : 1, i = survol;
                for (int n = 0; n < zones.Count; n++) { i = i < 0 ? (d > 0 ? 0 : zones.Count - 1) : (i + d + zones.Count) % zones.Count; if (zones[i].Active) break; }
                Survoler(i); return true;
            }
            if (survol >= 0 && zones[survol].Active)
            {
                var z = zones[survol];
                if (t == Keys.Enter || t == Keys.Space || (t == Keys.Right && z.Retour != null)) { z.Clic(); return true; }
                if (t == Keys.Left && z.Retour != null) { z.Retour(); return true; }
            }
            return base.ProcessCmdKey(ref m, t);
        }

        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style |= 0x20000; return c; } }   // reductible depuis la barre des taches

        // ------------------------------------------------------------------ etat et actions

        void Actualiser()
        {
            try { jeu.Reprendre(); jeu.Memoriser(r); } catch (Exception x) { Journal.Note("Version not saved: {0}", x.Message); }
            try { version = jeu.Version(r); }
            catch (Exception x) { version = new EtatVersion { Niveau = Niveau.Inconnu, Titre = "Version not readable", Conseil = x.Message }; }
            if (!jeu.Inscriptible) Dire("Game found in " + jeu.Dossier, Dessin.Gris);
            else if (!Jeu.DirectPlayPresent) Dire("DirectPlay is off. Turn it on in \"Turn Windows features on or off\", Legacy Components.", Dessin.Or);
            else if (!jeu.DgVoodooPresent) Dire("dgVoodoo 2.87.5 will be downloaded from its official release at the first launch.", Dessin.Gris);
            else Dire(jeu.Dossier, Dessin.Gris);
            Construire();
        }

        void Dire(string t, Color c) { statut = t; couleur = c; Invalidate(); }
        void Erreur(Exception x) { Journal.Note("ERROR: {0}", x); Dire(x.Message, Dessin.Or); }
        void SurFenetre(Action a) { if (IsDisposed || !IsHandleCreated) return; try { BeginInvoke(a); } catch (InvalidOperationException) { } }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (r.VerifierMaj) VerifierMaj();
            if (direct && jeu.Inscriptible) Jouer(r.Mode);
        }

        void ChoisirDossier()
        {
            string cible;
            using (var d = new FolderBrowserDialog { Description = "Choose a place outside Program Files. A folder named \"The Gladiators\" is created there.", SelectedPath = Directory.Exists(@"C:\Jeux") ? @"C:\Jeux" : @"C:\" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                cible = Path.Combine(d.SelectedPath, "The Gladiators");
            }
            Copier(cible);
        }

        /// <summary>Operation courte sur les fichiers du jeu, puis relecture de la version.</summary>
        void Changer(Action a, string fait)
        {
            if (occupe) return;
            try { a(); Actualiser(); Dire(fait, Dessin.Cyan); } catch (Exception x) { Actualiser(); Erreur(x); }
        }

        void Passer(Etat e)
        {
            vue = Vue.Accueil;
            Changer(() => jeu.Passer(e, r), "Done: the game is now on " + e.Nom + ". The other version is kept.");
        }

        /// <summary>Plusieurs installations, ou jeu deplace : l'utilisateur montre le bon dossier.</summary>
        void ChangerJeu()
        {
            using (var d = new FolderBrowserDialog { Description = "Choose the folder that contains \"The Gladiators.exe\".", ShowNewFolderButton = false, SelectedPath = jeu.Dossier })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (!File.Exists(Path.Combine(d.SelectedPath, Jeu.NomExe))) { Dire("\"The Gladiators.exe\" is not in this folder.", Dessin.Or); return; }
                jeu = new Jeu(d.SelectedPath); Jeu.Retenir(jeu.Dossier); r = Reglages.Charger(jeu.FichierReglages);
            }
            vue = Vue.Accueil; Actualiser();
        }

        /// <summary>Installe une edition depuis ses CD, a cote de celle en place, puis passe a la nouvelle.</summary>
        void InstallerJeu()
        {
            using (var i = new Installation(false))
            {
                if (jeu.Inscriptible) Cd.RemettreNumero(jeu.Reserve);   // retient le numero du jeu en place avant qu'une autre edition apporte le sien
                if (i.ShowDialog(this) != DialogResult.OK) return;
                jeu = new Jeu(i.Dossier); Jeu.Retenir(jeu.Dossier); r.Enregistrer(jeu.FichierReglages); r = Reglages.Charger(jeu.FichierReglages);
            }
            Journal.Note("Installed from CD");
            vue = Vue.Accueil; Actualiser(); Dire("Installed and checked. Keep the last CD in the drive to play.", Dessin.Cyan);
        }

        void Copier(string cible)
        {
            Travail(() =>
            {
                int der = -1;
                jeu.CopierVers(cible, n => { if (n != der) { der = n; SurFenetre(() => Dire("Copying the game: " + n + " %", Dessin.Clair)); } });
                var neuf = new Jeu(cible);
                if (!neuf.Inscriptible) throw new InvalidOperationException("Copied, but \"" + cible + "\" is read-only too. Choose another place.");
                Jeu.Retenir(cible); r.Enregistrer(neuf.FichierReglages); jeu = neuf;
            }, () => Dire("Ready to play. The game is now in " + jeu.Dossier, Dessin.Cyan));
        }

        void Jouer(string mode)
        {
            if (occupe) return;
            if (Jeu.EnCours()) { Dire("The game is already running.", Dessin.Or); return; }
            r.Mode = mode; Process p = null;
            Travail(() =>
            {
                r.Enregistrer(jeu.FichierReglages);
                jeu.Preparer(r, t => SurFenetre(() => Dire(t, Dessin.Clair)));
                Cd.RemettreNumero(jeu.Reserve);
                Cd.Presenter(jeu.Reserve);
                SurFenetre(() => Dire("Starting the game… It can take up to 30 seconds.", Dessin.Clair));
                p = jeu.Lancer(r);
                jeu.Suivre(p, r);
                if (jeu.Demarre) jeu.Memoriser(r, 1);
                SurFenetre(() => Dire("The game is running.", Dessin.Clair));
                jeu.Surveiller(p, r);
                Journal.Note("Game closed, code 0x{0:X8}", p.ExitCode);
                if (!jeu.Demarre && (jeu.NumeroRefuse || p.ExitCode != 0)) jeu.Memoriser(r, -1);
            }, () =>
            {
                if (direct && p.ExitCode == 0) { Close(); return; }
                if (!jeu.Demarre && (jeu.NumeroRefuse || p.ExitCode != 0))
                {
                    Aller(Vue.Accueil);
                    Dire((jeu.NumeroRefuse ? "This version probably refused your serial number. " : "The game stopped at startup. ") + (version.Action == Action12.Revenir ? "The button above takes you back." : jeu.NumeroRefuse ? "Check it against your box." : "Details: FILES AND LOG."), Dessin.Or);
                }
                else if (p.ExitCode != 0) Dire(string.Format("The game stopped with code 0x{0:X8}. Details: FILES AND LOG.", p.ExitCode), Dessin.Or);
            });
        }

        void Travail(Action a, Action fin)
        {
            occupe = true; Construire();
            new Thread(() =>
            {
                Thread.CurrentThread.CurrentUICulture = Programme.Anglais;
                Exception err = null;
                try { a(); } catch (Exception x) { err = x; }
                SurFenetre(() => { occupe = false; Actualiser(); if (err != null) Erreur(err); else if (fin != null) fin(); });
            }) { IsBackground = true }.Start();
        }

        /// <summary>Rendu de la fenetre dans un fichier (documentation, verification) ; ne lance rien.</summary>
        public void Capturer(string f, int page)
        {
            Aller((Vue)Math.Max(0, Math.Min(4, page))); survol = Options.Length > 0 ? zones.Count - Options.Length : 0;
            using (var b = new Bitmap(ClientSize.Width, ClientSize.Height)) { DrawToBitmap(b, new Rectangle(Point.Empty, ClientSize)); b.Save(f, ImageFormat.Png); }
        }
    }
}
