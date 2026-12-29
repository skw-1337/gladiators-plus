// Tests du lanceur, sans aucun fichier du jeu : faux dossiers temporaires, la vraie d3drm.dll est chargee.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

namespace GladiatorsPlus
{
    static class Tests
    {
        static int echecs, total;
        static void Verifier(string nom, bool ok) { total++; if (!ok) echecs++; Console.WriteLine((ok ? "ok     " : "ECHEC  ") + nom); }
        static bool Refuse(Action a) { try { a(); return false; } catch (InvalidOperationException) { return true; } }

        [StructLayout(LayoutKind.Sequential)] struct V { public float X, Y, Z; }
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Norme(ref V v);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Tourne(out V r, ref V v, ref V axe, float t);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string f);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi)] static extern IntPtr GetProcAddress(IntPtr h, string n);
        static bool Proche(V a, float x, float y, float z) { return Math.Abs(a.X - x) < 1e-5 && Math.Abs(a.Y - y) < 1e-5 && Math.Abs(a.Z - z) < 1e-5; }

        static void Ecrit(string f, string t) { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, t); }
        static string Lu(string d, string n) { string f = Path.Combine(d, n); return File.Exists(f) ? File.ReadAllText(f) : null; }

        /// <summary>Processus lance par le test des coupures : s'arrete net a l'etape demandee, comme une coupure de courant.</summary>
        static int Coupure(string d, string quoi, int n)
        {
            var s = new Sauvegardes(d) { EnCours = () => false }; s.Etape = x => { if (n-- == 0) System.Diagnostics.Process.GetCurrentProcess().Kill(); };
            if (quoi == "garder") s.Garder("test"); else s.Revenir(s.Liste().Last());
            return 7;   // toutes les etapes sont passees
        }
        static int Couper(string d, string quoi, int n)
        {
            using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "/coupure \"" + d + "\" " + quoi + " " + n) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(); return p.ExitCode; }
        }

        static void Sauver(string racine)
        {
            string d = Path.Combine(racine, "parties"), partie = @"Data\Save\Save_1.sav"; Ecrit(Path.Combine(d, "dataGameStat.dct"), "progression 1"); Ecrit(Path.Combine(d, "dataCfg.dct"), "options 1"); Ecrit(Path.Combine(d, partie), "partie 1"); Ecrit(Path.Combine(d, "Data01.dat"), "jeu"); Ecrit(Path.Combine(d, "a.save"), "autre");
            var s = new Sauvegardes(d) { EnCours = () => false };
            Verifier("sauvegardes : les bons fichiers", s.Presentes().Select(x => x.Nom).SequenceEqual(new[] { "dataCfg.dct", "dataGameStat.dct", partie }));
            var c1 = s.Garder("Before a start"); Verifier("premiere copie complete", c1 != null && s.Liste().Count == 1 && s.Intacte(s.Liste()[0]) && Lu(c1.Dossier, partie) == "partie 1");
            Verifier("rien n'a change : pas de nouvelle copie", s.Garder("x") == null && s.Liste().Count == 1);
            Ecrit(Path.Combine(d, "dataGameStat.dct"), "progression 2"); Ecrit(Path.Combine(d, partie), "partie 2"); Ecrit(Path.Combine(d, @"Data\Save\Save_2.sav"), "neuve");
            Verifier("changement : copie", s.Garder("x") != null && s.Liste().Count == 2);
            Ecrit(Path.Combine(d, "dataGameStat.dct"), "progression 3");
            s.Revenir(s.Liste().Last());
            Verifier("retour : anciennes sauvegardes revenues, la neuve reste", Lu(d, "dataGameStat.dct") == "progression 1" && Lu(d, partie) == "partie 1" && Lu(d, @"Data\Save\Save_2.sav") == "neuve");
            Verifier("retour : l'etat d'avant est copie d'abord", s.Liste().Count == 3 && Lu(s.Liste()[0].Dossier, "dataGameStat.dct") == "progression 3" && s.Intacte(s.Liste()[0]));
            s.Revenir(s.Liste()[0]); Verifier("retour annule : tout est revenu", Lu(d, "dataGameStat.dct") == "progression 3" && Lu(d, partie) == "partie 2");
            Verifier("aucun reste provisoire", !Directory.GetFiles(d, "*.gp-new", SearchOption.AllDirectories).Any() && !File.Exists(Path.Combine(s.Racine, "restore.txt")));
            var ab = s.Liste().Last(); Ecrit(Path.Combine(ab.Dossier, partie), "abimee"); int nb = s.Liste().Count;
            Verifier("copie abimee : refusee, rien ne change", Refuse(() => s.Revenir(ab)) && Lu(d, partie) == "partie 2" && s.Liste().Count == nb); Ecrit(Path.Combine(ab.Dossier, partie), "partie 1");
            Ecrit(Path.Combine(s.Racine, @"incomplete\list.txt"), "Gladiators Plus saves 1|5|x\r\nabc"); Verifier("copie incomplete : ignoree, pas effacee", s.Liste().Count == nb && Directory.Exists(Path.Combine(s.Racine, "incomplete")));
            Ecrit(Path.Combine(s.Racine, @"piege\list.txt"), "Gladiators Plus saves 1|5|x\r\nAA|1|5|..\\..\\x\r\nend|1"); Verifier("copie qui sort du dossier : ignoree", s.Liste().Count == nb);
            s.EnCours = () => true; Verifier("jeu ouvert : retour refuse", Refuse(() => s.Revenir(s.Liste()[0]))); s.EnCours = () => false;
            using (File.Open(Path.Combine(d, partie), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { bool leve = false; try { s.Garder("x", true); } catch (IOException) { leve = true; } Verifier("sauvegarde verrouillee : erreur dite, copies gardees", leve && s.Liste().Count == nb); }
            File.SetAttributes(Path.Combine(d, partie), FileAttributes.ReadOnly); s.Revenir(s.Liste().Last()); Verifier("fichier en lecture seule : retour possible", Lu(d, partie) == "partie 1");

            // disque plein, puis coupure nette, a chaque etape : l'etat du joueur existe toujours en entier
            foreach (bool coupe in new[] { false, true })
                foreach (var quoi in new[] { "garder", "revenir" })
                {
                    bool fini = false, bon = true; int n = 0;
                    for (; !fini && n < 40; n++)
                    {
                        string e = Path.Combine(racine, "etape-" + coupe + quoi + n); Action<string> poser = v => { Ecrit(Path.Combine(e, "dataGameStat.dct"), "p" + v); Ecrit(Path.Combine(e, "dataCfg.dct"), "o" + v); Ecrit(Path.Combine(e, partie), "s" + v); };
                        poser("1"); var z = new Sauvegardes(e) { EnCours = () => false }; z.Garder("a"); poser("2");
                        if (coupe) fini = Couper(e, quoi, n) == 7;
                        else { int m = n; z.Etape = x => { if (m-- == 0) throw new IOException("disque plein"); }; try { if (quoi == "garder") z.Garder("b"); else z.Revenir(z.Liste().Last()); fini = true; } catch (IOException) { } z.Etape = x => { }; }
                        Func<string, bool> est = v => Lu(e, "dataGameStat.dct") == "p" + v && Lu(e, "dataCfg.dct") == "o" + v && Lu(e, partie) == "s" + v;
                        bool dansCopie = z.Liste().Any(c => z.Intacte(c) && Lu(c.Dossier, "dataGameStat.dct") == "p2" && Lu(c.Dossier, partie) == "s2");
                        if (!coupe && !fini) bon &= est("2");   // echec : tout de suite comme avant
                        bon &= est("2") || dansCopie; z.Reprendre();
                        bon &= (est("2") || est("1") && quoi == "revenir" && dansCopie) && z.Liste().All(z.Intacte) && z.Liste().Any(c => Lu(c.Dossier, partie) == "s1");
                        z.Garder("c"); bon &= z.Liste().Count >= 1 && !Directory.GetFiles(e, "*.gp-new", SearchOption.AllDirectories).Any(f => !est("1") && !est("2")) && !Directory.Exists(Path.Combine(z.Racine, "copying.tmp"));
                    }
                    Verifier((coupe ? "coupure nette" : "disque plein") + " a chaque etape (" + quoi + ", " + n + " cas) : rien de perdu", bon && fini && n > 4);
                }

            // nombre de copies
            string g = Path.Combine(racine, "beaucoup"); var h = new Sauvegardes(g) { EnCours = () => false };
            Ecrit(Path.Combine(g, "dataGameStat.dct"), "ancienne progression"); Ecrit(Path.Combine(g, "dataCfg.dct"), "0"); h.Garder("x"); Ecrit(Path.Combine(g, "dataGameStat.dct"), "progression");
            for (int i = 1; i < 30; i++) { Ecrit(Path.Combine(g, "dataCfg.dct"), i.ToString()); h.Garder("x"); }
            Verifier("20 copies au plus, l'ancienne progression n'est pas chassee par les options", h.Liste().Count == Sauvegardes.Maximum && Lu(h.Liste().Last().Dossier, "dataGameStat.dct") == "ancienne progression" && Lu(h.Liste()[0].Dossier, "dataCfg.dct") == "29");
            for (int i = 0; i < 25; i++) { Ecrit(Path.Combine(g, "dataGameStat.dct"), "p" + i); h.Garder("x"); }
            var vieille = h.Liste().Last(); h.Revenir(vieille); Verifier("retour a la plus ancienne : elle n'est pas retiree pendant le retour", h.Liste().Any(c => c.Nom == vieille.Nom) && Lu(g, "dataGameStat.dct") == Lu(vieille.Dossier, "dataGameStat.dct"));
            string vide = Path.Combine(racine, "vide"); Directory.CreateDirectory(vide); Verifier("aucune sauvegarde : rien a faire", new Sauvegardes(vide).Garder("x") == null && !Directory.Exists(Path.Combine(vide, "_GladiatorsPlus")));
        }

        static void AideCd(string d)
        {
            string deux = Path.Combine(d, @"img\Disc 2.iso"), brute = Path.Combine(d, @"brut\d.img"), autre = Path.Combine(d, @"img\autre.iso"), reserve = Path.Combine(d, "reserve"), image; Directory.CreateDirectory(reserve);
            Iso(deux, false, "THEGLADI.ZOG", new byte[100]); Iso(brute, true, "THEGLA~1.ZOG", new byte[100]); Iso(autre, false, "A.TXT", new byte[10]);
            Verifier("aide CD : bonne image .iso", Cd.Choisir(deux, out image) == null && image == deux);
            Verifier("aide CD : bon CD, autre format", Cd.Choisir(brute, out image).Contains("only opens .iso") && image == null);
            File.Copy(brute, Path.ChangeExtension(brute, ".iso")); Verifier("aide CD : image brute renommee .iso", Cd.Choisir(Path.ChangeExtension(brute, ".iso"), out image).Contains("only opens .iso"));
            Verifier("aide CD : autre disque", Cd.Choisir(autre, out image).Contains("not the last disc"));
            Ecrit(Path.Combine(d, "x.iso"), "rien"); Ecrit(Path.Combine(d, "x.zip"), "rien"); Verifier("aide CD : fichier illisible, archive", Cd.Choisir(Path.Combine(d, "x.iso"), out image).Contains("could not be read") && Cd.Choisir(Path.Combine(d, "x.zip"), out image).Contains("Extract it"));
            string perdue; Verifier("aide CD : rien de retenu", Cd.ImageRetenue(reserve, out perdue) == null && perdue == null);
            Ecrit(Path.Combine(reserve, "disque.txt"), deux); Verifier("aide CD : image retenue", Cd.ImageRetenue(reserve) == deux); File.Delete(deux);
            Verifier("aide CD : image disparue, le dit", Cd.ImageRetenue(reserve, out perdue) == null && perdue == deux);
        }

        static void RapportEtControle(string racine)
        {
            string t = Rapport.Nettoyer("game: C:\\Jeux\\Chez Zoe\\Gladiators\\x.dll\r\nmounted: D:\\Zoe perso\\cd 2.iso (ok)\r\nC:\\Users\\zoe\\a.txt\r\n\\\\PC-ZOE\\partage\\b.txt\r\nZoe, PC-ZOE, Zoetrope\r\nN: ABCD-1234-EFGH abcd1234efgh ABCD 1234 EFGH", @"C:\Jeux\Chez Zoe\Gladiators", new[] { "Zoe", "PC-ZOE" }, new[] { "ABCD-1234-EFGH", null, "" });
            Verifier("rapport : ni nom, ni dossier, ni numero", !System.Text.RegularExpressions.Regex.IsMatch(t, @"(?i)\bzoe\b|abcd|1234|perso|partage|Users") && t.Contains("Zoetrope") && t.Contains(@"<game folder>\x.dll") && t.Contains("cd 2.iso (ok)") && t.Contains("a.txt"));
            string d = Path.Combine(racine, "controle"); Ecrit(Path.Combine(d, Jeu.NomExe), "exe"); var j = new Jeu(d); var r = new Reglages(); r.VersionApprise = j.ShaExe() + "=1.0.0"; Ecrit(Path.Combine(j.Reserve, "numero.txt"), "WXYZ-98765-QQQ"); Journal.Note("test {0}", "WXYZ98765QQQ");
            Func<bool, bool, Dictionary<string, Constat>> x = (cd, num) => Controle.Examiner(j, j.Version(r), true, cd, num).ToDictionary(c => c.Nom);
            var l = x(false, true); Verifier("controle : rouge et vert", l["GAME"].Bon && l["VERSION"].Bon && l["WRITE ACCESS"].Bon && !l["GAME DISC"].Bon && !l["D3DRM.DLL"].Bon && !l["DGVOODOO"].Bon && l["SERIAL NUMBER"].Bon);
            Verifier("controle : reparer seulement ce qui peut l'etre", l["D3DRM.DLL"].Reparer != null && l["GAME DISC"].Reparer != null && l["GAME"].Reparer == null && x(true, false)["SERIAL NUMBER"].Reparer == null);
            l["D3DRM.DLL"].Reparer(z => { }); Verifier("controle : d3drm.dll reparee", x(true, true)["D3DRM.DLL"].Bon && x(true, true)["GAME DISC"].Bon);
            Ecrit(Path.Combine(d, "DataZPatch003.dat"), "x"); l = x(true, true); Verifier("controle : reste de 1.2 repare", !l["VERSION"].Bon && l["VERSION"].Reparer != null); if (!Jeu.EnCours()) { l["VERSION"].Reparer(z => { }); Verifier("controle : version de nouveau bonne", x(true, true)["VERSION"].Bon); }
            string rap = Rapport.Texte(j, r, j.Version(r), x(true, true).Values); string f = Rapport.Enregistrer(j, rap);
            Verifier("rapport : complet, sans numero ni dossier", rap.Contains("Windows") && rap.Contains("FpsMax = 60") && rap.Contains("[ok]") && !rap.Contains("98765") && !rap.Contains(racine) && File.ReadAllText(f) == rap);
            Verifier("rapport : dit la version de Windows", Rapport.Windows().Contains("build"));

            // reglages d'image tout prets
            var q = new Reglages(); Verifier("image : d'origine = Balanced", q.Pret == "equilibre");
            q = new Reglages { Rendu = "3x", Antialiasing = "2x", Anisotrope = 8, FpsMax = 0 }; Verifier("image : melange = Custom, rien ne change a la lecture", q.Pret == "perso" && q.Rendu == "3x");
            q.Pret = "leger"; Verifier("image : Light PC", q.Pret == "leger" && q.Rendu == "unforced" && q.Antialiasing == "off" && q.FpsMax == 0);
            q.Pret = "beau"; string ini = Path.Combine(racine, "perso.ini"); q.Enregistrer(ini); q = Reglages.Charger(ini); q.Pret = "perso"; Verifier("image : le melange du joueur revient, meme apres fermeture", q.Rendu == "3x" && q.Antialiasing == "2x" && q.Anisotrope == 8);
            q = new Reglages(); q.Pret = "perso"; Verifier("image : Custom sans melange garde, sans effet", q.Pret == "equilibre");
        }

        /// <summary>Dessine toutes les pages d'un faux jeu, sans rien afficher, et rend les textes qui ne tiennent pas.</summary>
        static List<string> Pages(string d, float echelle, string sortie)
        {
            var coupes = new List<string>(); string page = ""; Dessin.TexteCoupe = t => coupes.Add(page + " : " + t); Fenetre.EchelleForcee = echelle;
            if (!File.Exists(Path.Combine(d, Jeu.NomExe)))
            {
                Ecrit(Path.Combine(d, Jeu.NomExe), "exe"); Ecrit(Path.Combine(d, "DataZPatch001.dat"), "1"); Ecrit(Path.Combine(d, "DataZPatch002.dat"), "2"); var s = new Sauvegardes(d) { EnCours = () => false };
                for (int i = 0; i < 7; i++) { Ecrit(Path.Combine(d, "dataGameStat.dct"), new string('p', 1800 + i)); Ecrit(Path.Combine(d, @"Save\Save_" + i + ".sav"), new string('s', 90000)); s.Garder(i == 3 ? "Before going back" : i == 5 ? "Made by you" : "Before a start"); }
                var j0 = new Jeu(d); new Reglages { VersionApprise = j0.ShaExe() + "=1.1.0" }.Enregistrer(j0.FichierReglages); Ecrit(Path.Combine(j0.Reserve, "disque.txt"), @"C:\absente\Disc 2.iso");
            }
            var j = new Jeu(d);
            for (int p = 0; p < 8; p++) using (var f = new Fenetre(j, false)) { page = "page " + p; f.Capturer(Path.Combine(sortie, "page" + p + "-" + (int)(echelle * 100) + ".png"), p); }
            for (int p = 8; p < 10; p++)
                using (Dialogue i = p == 8 ? (Dialogue)new Installation(false) : new AideDisque(j.Reserve, true))
                {
                    page = "page " + p; i.Capturer(Path.Combine(sortie, "page" + p + "-" + (int)(echelle * 100) + ".png"));
                    foreach (var e in i.Controls.OfType<System.Windows.Forms.Label>()) { var m = System.Windows.Forms.TextRenderer.MeasureText(e.Text, e.Font, new System.Drawing.Size(e.Width, 9999), System.Windows.Forms.TextFormatFlags.WordBreak); if (m.Height > e.Height || m.Width > e.Width) coupes.Add(page + " : " + e.Text); }
                    foreach (System.Windows.Forms.Control a in i.Controls) foreach (System.Windows.Forms.Control b in i.Controls) if (a != b && a.Bounds.IntersectsWith(b.Bounds)) coupes.Add(page + " : " + a.Text + " touche " + b.Text);
                }
            // tous les textes possibles des pages a voyants
            using (var bmp = new System.Drawing.Bitmap(10, 10)) using (var g = System.Drawing.Graphics.FromImage(bmp))
                foreach (bool bon in new[] { false, true }) foreach (var c in Controle.Examiner(j, new EtatVersion { Titre = "English disc version did not start" }, bon, bon, bon)) { page = "voyant"; using (var f = Dessin.Texte(12.5f)) Dessin.Ecrire(g, c.Texte, f, Dessin.Gris, new System.Drawing.RectangleF(206, 0, 366, 36)); }
            Dessin.TexteCoupe = null; Fenetre.EchelleForcee = 0; return coupes;
        }

        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 4 && args[0] == "/coupure") return Coupure(args[1], args[2], int.Parse(args[3]));
            // /images dossier : dessine toutes les pages d'un faux jeu, sans fenetre visible
            if (args.Length == 2 && args[0] == "/images") { Directory.CreateDirectory(args[1]); foreach (var k in new[] { 1f, 1.25f, 1.5f }) foreach (var x in Pages(Path.Combine(args[1], "The Gladiators"), k, args[1])) Console.WriteLine(k + " COUPE " + x); return 0; }
            string racine = Path.Combine(Path.GetTempPath(), "gladiators-plus-tests-" + Guid.NewGuid().ToString("N"));
            try { Lancer(racine); } catch (Exception e) { Verifier("exception : " + e, false); }
            finally { try { Directory.Delete(racine, true); } catch { } }
            Console.WriteLine("{0} verifications, {1} echec(s)", total, echecs);
            return echecs;
        }

        static EtatVersion J(string v, bool solo = false, bool multi = false, bool donnees12 = false, bool identique = false, string secours = null, int marche = 0)
        {
            return Jeu.Juger(new Indices { Version = v, Solo = solo, Multi = multi, Donnees12 = donnees12, AncienIdentique = identique, Secours = secours, Marche = marche });
        }

        static byte[] Octets(params object[] v)
        {
            var m = new MemoryStream(); var w = new BinaryWriter(m);
            foreach (var x in v) { if (x is int) w.Write((int)x); else if (x is uint) w.Write((uint)x); else if (x is byte) w.Write((byte)x); else if (x is long) w.Write((long)x); else if (x is byte[]) w.Write((byte[])x); else w.Write(System.Text.Encoding.ASCII.GetBytes((string)x)); }
            return m.ToArray();
        }

        static byte[] BlocInno(byte[] b) { var t = Octets(-1, b.Length); var m = Octets(Crc32.De(t, 0, 8), t); for (int i = 0; i < b.Length; i += 4096) { var c = b.Skip(i).Take(4096).ToArray(); m = Octets(m, Crc32.De(c, 0, c.Length), c); } return m; }

        /// <summary>Image ISO 9660 minimale ; brute = secteurs de 2352 octets (mode 2), comme les .img de CloneCD.</summary>
        static void Iso(string f, bool brute, params object[] fichiers)
        {
            var secteurs = new List<byte[]>(); for (int i = 0; i < 20; i++) secteurs.Add(new byte[2048]);
            var rep = Octets(new byte[] { 34, 0 }, 19, 0, 2048, 0, new byte[7], (byte)2, new byte[6], (byte)1, (byte)0); int p = 0;
            rep.CopyTo(secteurs[19], p); p += 34;
            for (int i = 0; i < fichiers.Length; i += 2)
            {
                var nom = System.Text.Encoding.ASCII.GetBytes((string)fichiers[i] + ";1"); var d = (byte[])fichiers[i + 1]; var e = new byte[(34 + nom.Length) / 2 * 2];
                e[0] = (byte)e.Length; BitConverter.GetBytes(secteurs.Count).CopyTo(e, 2); BitConverter.GetBytes(d.Length).CopyTo(e, 10); e[32] = (byte)nom.Length; nom.CopyTo(e, 33); e.CopyTo(secteurs[19], p); p += e.Length;
                for (int k = 0; k < d.Length; k += 2048) { var c = new byte[2048]; Array.Copy(d, k, c, 0, Math.Min(2048, d.Length - k)); secteurs.Add(c); }
            }
            Octets((byte)1, "CD001").CopyTo(secteurs[16], 0); rep.CopyTo(secteurs[16], 156);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            using (var w = File.Create(f)) foreach (var x in secteurs)
                {
                    if (brute) { var t = new byte[24]; for (int i = 1; i < 11; i++) t[i] = 255; t[15] = 2; w.Write(t, 0, 24); }
                    w.Write(x, 0, 2048); if (brute) w.Write(new byte[280], 0, 280);
                }
        }

        /// <summary>Faux jeu sur deux CD, avec un fichier a cheval sur les deux.</summary>
        static void Cds(string d)
        {
            var exe = System.Text.Encoding.ASCII.GetBytes("programme du jeu"); var gros = new byte[300000]; new Random(1).NextBytes(gros);
            Func<byte[], byte[]> z = b => { var m = new MemoryStream(); using (var c = new System.IO.Compression.DeflateStream(m, System.IO.Compression.CompressionMode.Compress, true)) c.Write(b, 0, b.Length); return Octets("zlb", (byte)0x1a, (byte)0x78, (byte)0xda, m.ToArray()); };
            byte[] z1 = z(exe), z2 = z(gros), tout = Octets(z1, z2); int coupe = z1.Length + 100000;
            Func<string, int, byte[]> entree = (nom, rang) => Octets(nom.Length + 6, "{app}\\" + nom, new byte[16], new byte[3], (byte)4, new byte[3], (byte)4, new byte[12], rang, new byte[16]);
            Func<int, int, int, byte[], byte[], byte[]> lieu = (a, b, debut, brut, comp) => Octets(a, b, debut, brut.Length, comp.Length - 4, Table.Adler32(1, brut, brut.Length), new DateTime(2002, 10, 2).ToFileTime(), 0, 0, (byte)2);
            Func<byte[], byte[], byte[]> exeInno = (interne, table) => Octets("MZ", new byte[46], "Inno", 256 + interne.Length + table.Length, ~(256 + interne.Length + table.Length), new byte[196], interne, table, "rDlPtS02", new byte[28], 256 + interne.Length, interne.Length > 0 ? 256 : 0);
            Func<bool, byte[]> inst = faux => { var g = (byte[])gros.Clone(); if (faux) g[5]++; return exeInno(new byte[0], Octets(System.Text.Encoding.ASCII.GetBytes("Inno Setup Setup Data (3.0.1)".PadRight(64, '\0')), BlocInno(Octets(new byte[40], entree(Jeu.NomExe, 0), entree("Data01.dat", 1), new byte[60])), BlocInno(Octets(lieu(1, 1, 12, exe, z1), lieu(1, 2, 12 + z1.Length, g, z2))))); };
            byte[] b1 = Octets("idska32", (byte)0x1a, 0, tout.Take(coupe).ToArray()), b2 = Octets("idska32", (byte)0x1a, 0, tout.Skip(coupe).ToArray());
            foreach (bool brute in new[] { false, true })
            {
                string n = brute ? "brute" : "iso", c1 = Path.Combine(d, n, "Disk-1", "CD1", "IMAGE.img"), c2 = Path.Combine(d, n, "Disk-2", "CD2", "IMAGE.img"), cible = Path.Combine(d, "jeu " + n);
                Iso(c1, brute, "THEGLA~1.BIN", b1, "THEGLA~1.EXE", inst(false)); Iso(c2, brute, "THEGLA~2.BIN", b2);
                Verifier("CD (" + n + ") : CD 1 reconnu, CD 2 trouve a cote", Cd.EstCd1(c1) && !Cd.EstCd1(c2) && Cd.Deuxieme(c1) == c2);
                if (brute) { File.WriteAllText(Path.ChangeExtension(c1, ".ccd"), "x"); c1 = Path.ChangeExtension(c1, ".ccd"); }
                Cd.Installer(c1, c2, cible, null, x => { });
                Verifier("CD (" + n + ") : fichiers identiques", File.ReadAllBytes(Path.Combine(cible, Jeu.NomExe)).SequenceEqual(exe) && File.ReadAllBytes(Path.Combine(cible, "Data01.dat")).SequenceEqual(gros));
                Verifier("CD (" + n + ") : dossier occupe refuse", Refuse(() => Cd.Installer(c1, c2, cible, null, x => { })));
                Verifier("CD (" + n + ") : CD 2 absent, le dit", Refuse(() => Cd.Installer(c1, null, cible + " 2", null, x => { })));
            }
            // un seul CD, donnees dans l'exe, numero fourni par l'installateur (edition russe)
            Func<string, int, byte[]> entree2 = (nom, rang) => Octets(nom.Length + 6, "{app}\\" + nom, new byte[12], new byte[3], (byte)4, new byte[3], (byte)4, new byte[12], rang, new byte[16]);
            string cle = @"Software\Eugen Systems\The Gladiators", ru = Path.Combine(d, "ru.mdf");
            Iso(ru, false, "SETUP.EXE", exeInno(tout, Octets(System.Text.Encoding.ASCII.GetBytes("Inno Setup Setup Data (2.0.17)".PadRight(64, '\0')), BlocInno(Octets(new byte[40], entree2(Jeu.NomExe, 0), entree2("Data01.dat", 1), entree2(Jeu.NomExe, 1), cle.Length, cle, 9, "RegNumber", 7, "AB-1234", new byte[60])), BlocInno(Octets(lieu(1, 1, 0, exe, z1), lieu(1, 1, z1.Length, gros, z2))))));
            Verifier("examen : edition inconnue signalee, sans installer", Cd.Examiner(ru, null).Texte.Contains("not a Windows program") && !Directory.Exists(Path.Combine(d, "jeu ru")));
            Verifier("CD unique : reconnu", Cd.EstCd1(ru)); string cr = Path.Combine(d, "jeu ru"); Cd.Installer(ru, null, cr, null, x => { }, true);
            Verifier("CD unique : fichiers identiques, numero du CD garde pour ce jeu", File.ReadAllBytes(Path.Combine(cr, "Data01.dat")).SequenceEqual(gros) && File.ReadAllText(Path.Combine(cr, @"_GladiatorsPlus\numero.txt")) == "AB-1234");
            Verifier("numero : celui du jeu revient", Cd.Retenu("A", "B", "B") == "A"); Verifier("numero : premier lancement, celui du PC", Cd.Retenu(null, "B", null) == "B");
            Verifier("numero : change a la main, le nouveau est garde", Cd.Retenu("A", "C", "A") == "C"); Verifier("numero : aucun", Cd.Retenu(null, null, null) == null);
            string x3 = Path.Combine(d, "autre2.iso"); var petit = new byte[900]; petit[3] = 7; var zp = z(petit);
            var bp = Octets("idska32", (byte)0x1a, 0, zp);
            Iso(Path.Combine(d, "p1.iso"), false, "A.BIN", b1, "A.EXE", exeInno(new byte[0], Octets(System.Text.Encoding.ASCII.GetBytes("Inno Setup Setup Data (3.0.1)".PadRight(64, '\0')), BlocInno(Octets(new byte[40], entree(Jeu.NomExe, 0), entree("Data01.dbt", 1), new byte[60])), BlocInno(Octets(lieu(1, 1, 12, exe, z1), lieu(2, 2, 12, petit, zp))))));
            Iso(x3, false, "A.BIN", bp);
            Verifier("examen : bons CD ensemble", Cd.Examiner(Path.Combine(d, "p1.iso"), x3).Texte.Contains("Both discs match")); Verifier("examen : CD 2 d'une autre edition", Cd.Examiner(Path.Combine(d, "p1.iso"), Path.Combine(d, @"iso\Disk-2\CD2\IMAGE.img")).Texte.Contains("does not go with"));
            Verifier("examen : CD 2 manquant", Cd.Examiner(Path.Combine(d, "p1.iso"), null).Texte.Contains("choose disc 2"));
            string f1 = Path.Combine(d, "faux1.iso"), f2 = Path.Combine(d, @"iso\Disk-2\CD2\IMAGE.img"); Iso(f1, false, "A.BIN", b1, "A.EXE", inst(true)); bool leve = false;
            try { Cd.Installer(f1, f2, Path.Combine(d, "abime"), null, x => { }); } catch (InvalidDataException) { leve = true; }
            Verifier("CD abime : refuse, rien ne reste", leve && !Directory.GetDirectories(d, "abime*").Any());
            File.WriteAllText(Path.Combine(d, "texte.iso"), "pas un cd"); Verifier("fichier quelconque : pas un CD 1", !Cd.EstCd1(Path.Combine(d, "texte.iso")));
        }

        /// <summary>1.0, 1.1 et 1.2 factices, dans une langue non repertoriee : on doit toujours pouvoir revenir.</summary>
        static void Bascule(string d)
        {
            string exe = Path.Combine(d, Jeu.NomExe); Func<int, string> p = n => Path.Combine(d, "DataZPatch00" + n + ".dat");
            Directory.CreateDirectory(d); File.WriteAllText(exe, "exe 1.0");
            var j = new Jeu(d); var r = new Reglages { VersionApprise = "" };
            Func<string, Etat> choix = v => j.Disponibles(r).First(x => File.ReadAllText(x.Exe) == v);
            j.Memoriser(r); r.VersionApprise = j.ShaExe() + "=1.0.0"; j.Memoriser(r, 1);
            Verifier("1.0 gardee, a demarre", j.Disponibles(r).Count == 1 && choix("exe 1.0").Marche == 1 && choix("exe 1.0").Version == "1.0.0");
            // patch 1.1 installe par le joueur
            File.WriteAllText(exe, "exe 1.1"); File.WriteAllText(p(1), "un"); File.WriteAllText(p(2), "deux"); j.Memoriser(r);
            r.VersionApprise = j.ShaExe() + "=1.1.0"; j.Memoriser(r, 1);
            // patch 1.2, refuse
            File.WriteAllText(exe, "exe 1.2"); File.WriteAllText(p(3), "trois"); j.Memoriser(r); j.Memoriser(r, -1);
            var e = j.Version(r);
            Verifier("1.2 refusee : secours = 1.1", e.Action == Action12.Revenir && e.Secours.Version == "1.1.0" && e.Choix.Count == 3);
            using (File.Open(exe, FileMode.Open, FileAccess.Read, FileShare.Read))   // exe verrouille
            {
                bool leve = false; try { j.Passer(e.Secours, r); } catch (Exception) { leve = true; }
                Verifier("echec en cours de route : rien ne change", leve && File.ReadAllText(p(3)) == "trois" && !File.Exists(exe + ".tmp"));
            }
            Verifier("echec : exe toujours la", File.ReadAllText(exe) == "exe 1.2");
            j.Passer(e.Secours, r);
            Verifier("1.2 vers 1.1", File.ReadAllText(exe) == "exe 1.1" && File.Exists(p(1)) && File.Exists(p(2)) && !File.Exists(p(3)));
            j.Passer(choix("exe 1.0"), r);
            Verifier("1.1 vers 1.0", File.ReadAllText(exe) == "exe 1.0" && !File.Exists(p(1)) && !File.Exists(p(2)) && !File.Exists(p(3)));
            j.Passer(choix("exe 1.2"), r);
            Verifier("1.0 vers 1.2", File.ReadAllText(exe) == "exe 1.2" && File.ReadAllText(p(1)) == "un" && File.ReadAllText(p(2)) == "deux" && File.ReadAllText(p(3)) == "trois");
            Verifier("le refus est retenu", j.Version(r).Action == Action12.Revenir);
            j.Passer(choix("exe 1.1"), r); File.WriteAllText(p(3), "trois"); r.VersionApprise = j.ShaExe() + "=1.1.0"; j.Memoriser(r);
            Verifier("reste de 1.2 detecte malgre un demarrage passe", j.Version(r).Action == Action12.Reparer);
            j.Reparer(); Verifier("reste de 1.2 retire", !File.Exists(p(3)) && File.Exists(p(2)) && j.Version(r).Action == Action12.Aucune);
            File.WriteAllText(choix("exe 1.0").Exe, "abime"); var abime = j.Disponibles(r).First(x => File.ReadAllText(x.Exe) == "abime");
            bool refus = false; try { j.Passer(abime, r); } catch (IOException) { refus = true; }
            Verifier("copie abimee : refusee, rien ne change", refus && File.ReadAllText(exe) == "exe 1.1" && File.Exists(p(1)));
            // coupure en plein changement 1.1 vers 1.2 : donnees deja en place, exe pas encore remplace
            var douze = choix("exe 1.2"); File.Copy(douze.Exe, exe + ".tmp"); File.WriteAllLines(Path.Combine(j.Reserve, "passage.txt"), new[] { douze.Sha, string.Join("|", douze.Donnees) });
            j.Reprendre();
            Verifier("changement interrompu : termine", File.ReadAllText(exe) == "exe 1.2" && File.Exists(p(3)) && !File.Exists(exe + ".tmp") && !File.Exists(Path.Combine(j.Reserve, "passage.txt")));
            // joueur deja patche avant le premier lancement du lanceur : exe laisses par les patchs officiels
            string f = d + "-deja"; Directory.CreateDirectory(Path.Combine(f, "Old")); Directory.CreateDirectory(Path.Combine(f, "Old2"));
            File.WriteAllText(Path.Combine(f, Jeu.NomExe), "exe 1.2"); File.WriteAllText(Path.Combine(f, "Old", Jeu.NomExe), "exe 1.0"); File.WriteAllText(Path.Combine(f, "Old2", Jeu.NomExe), "exe 1.1");
            for (int n = 1; n < 4; n++) File.WriteAllText(Path.Combine(f, "DataZPatch00" + n + ".dat"), "x" + n);
            var k = new Jeu(f); r = new Reglages { VersionApprise = "" }; k.Memoriser(r, -1); e = k.Version(r);
            Verifier("deja en 1.2 : Old2 propose d'abord", e.Action == Action12.Revenir && e.Secours.Origine == "Old2" && e.Choix.Count == 3);
            k.Passer(e.Secours, r);
            Verifier("deja en 1.2 : retour par Old2", File.ReadAllText(k.Exe) == "exe 1.1" && File.Exists(Path.Combine(f, "DataZPatch002.dat")) && !File.Exists(Path.Combine(f, "DataZPatch003.dat")));
        }

        static void Lancer(string racine)
        {
            // version et conseils
            var e = J("1.0.0"); Verifier("1.0 : jouable, rassure sur le retour", e.Conseil.Contains("come back") && e.Action == Action12.Aucune);
            Verifier("1.1 solo : signale le multijoueur", J("1.1.0", solo: true).Titre.Contains("single player patch only"));
            e = J("1.1.0", true, true); Verifier("1.1 complete : bon", e.Niveau == Niveau.Bon && e.Conseil.Contains("serial number") && e.Action == Action12.Aucune);
            Verifier("1.1 sans donnees : le dit", J("1.1.0").Titre.Contains("missing"));
            Verifier("1.1 + reste de 1.2 : reparer", J("1.1.0", true, true, true, identique: true).Action == Action12.Reparer);
            Verifier("1.0 + reste de 1.2 : reparer", J("1.0.0", donnees12: true).Action == Action12.Reparer);
            Verifier("1.1 autre langue + reste de 1.2 : reparer", J(null, true, true, true, identique: true).Action == Action12.Reparer);
            Verifier("1.2 pas essayee : retour propose", J("1.2.0", true, true, true, secours: "1.1.0").Action == Action12.Revenir);
            Verifier("1.2 qui marche : aucun bouton", J("1.2.0", true, true, true, secours: "1.1.0", marche: 1).Action == Action12.Aucune && J("1.2.0", true, true, true, marche: 1).Niveau == Niveau.Bon);
            e = J("1.2.0", true, true, true); Verifier("1.2 sans secours : explique", e.Action == Action12.Aucune && e.Conseil.Contains("install the game again"));
            e = J(null, true, true, true, secours: "1.1.0"); Verifier("1.2 autre langue : reconnue a ses donnees", e.Action == Action12.Revenir && e.Titre.Contains("1.2"));
            foreach (var vb in new[] { "1.0.0", "1.1.0", "1.2.0", null })
                Verifier("bloquee au demarrage (" + (vb ?? "autre") + ") : retour propose", J(vb, true, true, secours: "1.0.0", marche: -1).Action == Action12.Revenir && J(vb, true, true, marche: -1).Action == Action12.Aucune);
            Verifier("inconnue : jouable", J(null).Niveau == Niveau.Inconnu && J(null).Action == Action12.Aucune);
            Verifier("rang des modes", Jeu.RangDuMode("solo") == 1 && Jeu.RangDuMode("reseau") == 2 && Jeu.RangDuMode("internet") == 3 && Jeu.RangDuMode("menu") == -1);
            Verifier("demo : 5 boutons, sans Internet", Jeu.RangValable(1, 5) && Jeu.RangValable(2, 5) && !Jeu.RangValable(3, 5) && Jeu.RangValable(3, 6) && !Jeu.RangValable(1, 3));
            Verifier("arret au numero de serie reconnu", Jeu.EstRefus("Violation d'acces a l'adresse 0040360A dans le module") && Jeu.EstRefus("Access violation at address 0040360a") && !Jeu.EstRefus("Access violation at address 00000000"));
            Verifier("fenetre anglaise : centre des boutons", Jeu.CentreDessine(1, 425) == new System.Drawing.Point(212, 288) && Jeu.CentreDessine(3, 850) == new System.Drawing.Point(425, 768));
            e = Jeu.Juger(new Indices { DisqueAnglais = true }); Verifier("disque anglais : reconnu", e.Titre.Contains("English") && e.Conseil.Contains("serial number"));
            e = J("1.2.0", secours: "1.1.0"); Jeu.Edition(e, Jeu.ShaRusse, 0); Verifier("russe : bon, pas de retour propose", e.Niveau == Niveau.Bon && e.Action == Action12.Aucune && e.Titre.Contains("Russian"));
            e = J(null, marche: -1); Jeu.Edition(e, Jeu.ShaJaponais, -1); Verifier("japonais refuse : dit quel numero", e.Conseil.Contains("Japanese number") && e.Titre.Contains("did not start"));
            Verifier("maj : plus recente", MiseAJour.Comparer(new Version("0.10.0"), new Version("0.9.0.0")) == MiseAJour.Etat.Disponible);
            Verifier("maj : identique ou plus ancienne", MiseAJour.Comparer(new Version("0.8"), new Version("0.8.0.0")) == MiseAJour.Etat.AJour && MiseAJour.Comparer(new Version("0.7.0"), new Version("0.8.0.0")) == MiseAJour.Etat.AJour);
            Verifier("maj : a jour seulement si GitHub a repondu", Enum.GetValues(typeof(MiseAJour.Etat)).Cast<MiseAJour.Etat>().All(x => MiseAJour.Annonce(new MiseAJour.Resultat { Etat = x }).EndsWith("up to date") == (x == MiseAJour.Etat.AJour)));
            Bascule(Path.Combine(racine, "bascule"));
            Cds(Path.Combine(racine, "cd"));
            Sauver(racine); AideCd(Path.Combine(racine, "aide")); RapportEtControle(racine);
            foreach (var k in new[] { 1f, 1.25f, 1.5f }) { string im = Path.Combine(racine, "images"); Directory.CreateDirectory(im); var l1 = Pages(Path.Combine(racine, "pages"), k, im); foreach (var x in l1) Console.WriteLine("       " + x); Verifier("aucun texte coupe a " + k * 100 + " %", l1.Count == 0); }

            // dossier du jeu factice
            string d = Path.Combine(racine, "jeu"); Directory.CreateDirectory(Path.Combine(d, "Old"));
            File.WriteAllText(Path.Combine(d, Jeu.NomExe), "faux exe"); File.WriteAllText(Path.Combine(d, "Data01.dat"), "donnees"); File.WriteAllText(Path.Combine(d, "unins000.exe"), "x"); File.WriteAllText(Path.Combine(d, "Old", "a.txt"), "a");
            var j = new Jeu(d); var r = new Reglages();
            Verifier("dossier inscriptible", j.Inscriptible && Directory.Exists(j.Originaux));
            Verifier("sonde d'ecriture effacee", !Directory.GetFiles(d, "*.tmp").Any());
            Verifier("exe non repertorie", j.Version(r).Niveau == Niveau.Inconnu);
            r.VersionApprise = j.ShaExe() + "=1.2.0";
            Verifier("version apprise du titre", j.Version(r).Version == "1.2.0");
            File.AppendAllText(j.Exe, "!");
            Verifier("version apprise oubliee si l'exe change", j.Version(r).Version == null);

            // reglages
            r.Mode = "internet"; r.FpsMax = 120; r.VSync = false; r.Enregistrer(j.FichierReglages);
            var r2 = Reglages.Charger(j.FichierReglages);
            Verifier("reglages relus", r2.Mode == "internet" && r2.FpsMax == 120 && !r2.VSync && r2.VersionApprise == r.VersionApprise);
            File.WriteAllLines(j.FichierReglages, new[] { "FpsMax = abc", "Inconnu = 1", "sans egal" });
            Verifier("reglages abimes : valeurs par defaut", Reglages.Charger(j.FichierReglages).FpsMax == 60);

            // dgVoodoo.conf : la section [Glide] ne doit pas bouger (sinon dgVoodoo rejette le fichier)
            string conf = Path.Combine(d, "dgVoodoo.conf");
            File.WriteAllLines(conf, new[] { "Version = 0x287", "[General]", "FullScreenMode = true", "[Glide]", "VideoCard                           = voodoo_2", "Antialiasing = off", "[DirectX]", "VideoCard                           = geforce", ";Antialiasing: commentaire", "Antialiasing = off", "VRAM = 4096" });
            r = new Reglages { Antialiasing = "8x" }; j.EcrireConf(r);
            var l = File.ReadAllLines(conf).ToList(); int gl = l.IndexOf("[Glide]"), dx = l.IndexOf("[DirectX]");
            Verifier("[Glide] intact", l[gl + 1].EndsWith("= voodoo_2") && l[gl + 2] == "Antialiasing = off");
            Verifier("[DirectX] ecrit", l[dx + 1].EndsWith("= internal3D") && l[dx + 3] == "Antialiasing = 8x" && l[dx + 4] == "VRAM = 256");
            Verifier("sans bordure", l.Contains("FullScreenMode = false") && l.Any(x => x.StartsWith("WindowedAttributes") && x.EndsWith("borderless, fullscreensize")));
            int nb = l.Count; j.EcrireConf(r); Verifier("reecriture sans doublon", File.ReadAllLines(conf).Length == nb);
            r.Affichage = "fenetre"; r.PasserIntro = true; Verifier("options du jeu", Jeu.Arguments(r) == "-NoIntro -UseWindow");
            Verifier("options de la DLL", Jeu.Environnement(new Reglages()) == "PC" && Jeu.Environnement(new Reglages { Affichage = "fenetre", CurseurNet = false }) == "");
            Verifier("correctifs coupes un par un", Jeu.Environnement(new Reglages { CorrectifMemoire = false }) == "PCm" && Jeu.Environnement(new Reglages { CorrectifEcranNoir = false }) == "PCt");
            File.Delete(conf);

            // d3drm.dll : un fichier etranger est mis de cote puis rendu
            string dll = Path.Combine(d, "d3drm.dll"); File.WriteAllText(dll, "etrangere");
            j.InstallerD3drm();
            Verifier("d3drm installee", File.ReadAllBytes(dll).SequenceEqual(File.ReadAllBytes(Jeu.D3drmFournie)) && File.ReadAllText(Path.Combine(j.Originaux, "d3drm.dll")) == "etrangere");
            j.InstallerD3drm(); Verifier("reinstallation sans effet", Directory.GetFiles(j.Originaux).Length == 1);
            // ZIP pas extrait en entier, fichier abime, lanceur remplace seul
            string bonne = Jeu.D3drmFournie; Jeu.D3drmFournie = Path.Combine(racine, "absente.dll");
            j.InstallerD3drm(); Verifier("DLL fournie absente, la bonne deja en place : rien a faire", File.ReadAllBytes(dll).SequenceEqual(File.ReadAllBytes(bonne)));
            File.WriteAllText(dll, "0.8.0 GladiatorsPlus-tas-"); j.InstallerD3drm(); Verifier("DLL fournie absente, ancienne en place : gardee", File.ReadAllText(dll).StartsWith("0.8.0"));
            File.WriteAllText(dll, "autre"); Verifier("DLL fournie absente : le dit, ne touche a rien", Refuse(() => j.InstallerD3drm()) && File.ReadAllText(dll) == "autre");
            File.WriteAllText(Jeu.D3drmFournie, "abimee"); Verifier("DLL fournie abimee : refusee, ne touche a rien", Refuse(() => j.InstallerD3drm()) && File.ReadAllText(dll) == "autre" && !File.Exists(dll + ".tmp"));
            Jeu.D3drmFournie = bonne; File.WriteAllText(dll, "0.8.0 GladiatorsPlus-tas-"); j.InstallerD3drm();
            Verifier("ancienne DLL du lanceur remplacee, sans copie", File.ReadAllBytes(dll).SequenceEqual(File.ReadAllBytes(bonne)) && Directory.GetFiles(j.Originaux).Length == 1);
            j.Restaurer(); Verifier("d3drm etrangere rendue", File.ReadAllText(dll) == "etrangere");
            j.Restaurer(); Verifier("restaurer deux fois ne l'efface pas", File.ReadAllText(dll) == "etrangere");
            File.WriteAllText(Path.Combine(d, "D3D8.dll"), "autre wrapper"); j.Restaurer();
            Verifier("wrapper etranger garde", File.ReadAllText(Path.Combine(d, "D3D8.dll")) == "autre wrapper");

            // copie hors de Program Files
            string c = Path.Combine(racine, "copie"); int der = 0; j.CopierVers(c, n => der = n);
            Verifier("copie complete", der == 100 && File.ReadAllText(Path.Combine(c, "Old", "a.txt")) == "a" && File.Exists(Path.Combine(c, Jeu.NomExe)) && File.Exists(j.Exe));
            Verifier("desinstalleur non copie", !File.Exists(Path.Combine(c, "unins000.exe")) && File.Exists(Path.Combine(d, "unins000.exe")));
            Verifier("aucun reste provisoire", !Directory.GetDirectories(racine, "*gladiators-plus-copy").Any());
            string q1 = Path.Combine(racine, "disque"); Directory.CreateDirectory(q1);
            Verifier("destination sans C:\\Jeux", Jeu.Destination(q1) == Path.Combine(q1, @"Games\The Gladiators"));
            Directory.CreateDirectory(Path.Combine(q1, @"Jeux\The Gladiators\x"));
            Verifier("destination libre dans Jeux", Jeu.Destination(q1) == Path.Combine(q1, @"Jeux\The Gladiators 2"));
            Directory.CreateDirectory(c + "3.gladiators-plus-copy"); File.WriteAllText(Path.Combine(c + "3.gladiators-plus-copy", "vieux"), ""); j.CopierVers(c + "3", n => { });
            Verifier("copie interrompue reprise proprement", File.Exists(Path.Combine(c + "3", Jeu.NomExe)) && !File.Exists(Path.Combine(c + "3", "vieux")));
            Verifier("copie refusee : dossier plein", Refuse(() => j.CopierVers(c, n => { })));
            Verifier("copie refusee : dans le jeu", Refuse(() => j.CopierVers(Path.Combine(d, "x"), n => { })));

            // fiches de version
            var ici = Assembly.GetExecutingAssembly().GetName().Version.ToString(); var fv = System.Diagnostics.FileVersionInfo.GetVersionInfo(Jeu.D3drmFournie);
            Verifier("fiche du programme complete, manifeste a la meme version", System.Diagnostics.FileVersionInfo.GetVersionInfo(Assembly.GetExecutingAssembly().Location).FileVersion == ici && File.ReadAllText(@"src\app.manifest").Contains("assemblyIdentity version=\"" + ici + "\""));
            Verifier("fiche de d3drm.dll : dit d'ou elle vient", fv.ProductName == "Gladiators Plus" && fv.CompanyName == "skw-1337" && fv.FileDescription.Contains("Not a Microsoft file"));

            // image .iso : montee sans lettre de lecteur (rien ne s'affiche), liberee aussitot
            string iso = Path.Combine(racine, "test.iso"); Iso(iso, false, "A.TXT", new byte[100000]);
            int mi = ImageIso.Monter(iso, ImageIso.LectureSeule | ImageIso.SansLettre); Verifier("image .iso montee par Windows (code " + mi + ")", mi == 0);
            Verifier("image .iso absente : erreur, sans exception", ImageIso.Monter(Path.Combine(racine, "rien.iso")) == 2);

            // fonctions de la DLL
            string f = Path.Combine(racine, "d3drm.dll"); File.Copy(Jeu.D3drmFournie, f);
            IntPtr h = LoadLibrary(f); Verifier("d3drm.dll chargee hors du jeu", h != IntPtr.Zero); if (h == IntPtr.Zero) return;
            var norme = (Norme)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h, "D3DRMVectorNormalize"), typeof(Norme));
            var tourne = (Tourne)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h, "D3DRMVectorRotate"), typeof(Tourne));
            var v = new V { X = 3, Y = 0, Z = 4 }; norme(ref v); Verifier("normaliser", Proche(v, 0.6f, 0, 0.8f));
            v = new V(); norme(ref v); Verifier("vecteur nul", Proche(v, 1, 0, 0));
            V q, x1 = new V { X = 1 }, axe = new V { Z = 2 }; tourne(out q, ref x1, ref axe, (float)(Math.PI / 2)); Verifier("quart de tour autour de Z", Proche(q, 0, 1, 0) && Proche(axe, 0, 0, 1));
        }
    }
}
