// Tests du lanceur, sans aucun fichier du jeu : faux dossiers temporaires, d3drm.dll integree chargee pour de vrai.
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

        static int Main()
        {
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
            Bascule(Path.Combine(racine, "bascule"));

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
            Verifier("d3drm installee", File.ReadAllBytes(dll).SequenceEqual(Jeu.D3drmIntegre()) && File.ReadAllText(Path.Combine(j.Originaux, "d3drm.dll")) == "etrangere");
            j.InstallerD3drm(); Verifier("reinstallation sans effet", Directory.GetFiles(j.Originaux).Length == 1);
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

            // fonctions de la DLL
            string f = Path.Combine(racine, "d3drm.dll"); File.WriteAllBytes(f, Jeu.D3drmIntegre());
            IntPtr h = LoadLibrary(f); Verifier("d3drm.dll chargee hors du jeu", h != IntPtr.Zero); if (h == IntPtr.Zero) return;
            var norme = (Norme)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h, "D3DRMVectorNormalize"), typeof(Norme));
            var tourne = (Tourne)Marshal.GetDelegateForFunctionPointer(GetProcAddress(h, "D3DRMVectorRotate"), typeof(Tourne));
            var v = new V { X = 3, Y = 0, Z = 4 }; norme(ref v); Verifier("normaliser", Proche(v, 0.6f, 0, 0.8f));
            v = new V(); norme(ref v); Verifier("vecteur nul", Proche(v, 1, 0, 0));
            V q, x1 = new V { X = 1 }, axe = new V { Z = 2 }; tourne(out q, ref x1, ref axe, (float)(Math.PI / 2)); Verifier("quart de tour autour de Z", Proche(q, 0, 1, 0) && Proche(axe, 0, 0, 1));
        }
    }
}
