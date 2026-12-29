// Gladiators Plus - dossier du jeu : recherche, version, copie hors de Program Files, d3drm.dll, dgVoodoo, lancement.
// Aucun fichier d'origine du jeu n'est modifie : le lanceur ajoute d3drm.dll, D3D8.dll et dgVoodoo.conf a cote de l'exe.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace GladiatorsPlus
{
    enum Niveau { Bon, Conseil, Inconnu }

    /// <summary>Ce que le bouton de la page d'accueil propose : revenir a la version de secours, ou retirer un reste de 1.2.</summary>
    enum Action12 { Aucune, Revenir, Reparer }

    /// <summary>Une version du jeu que l'on peut remettre en place.</summary>
    class Etat
    {
        public string Sha, Version, Exe, Origine; public string[] Donnees; public int Marche; public bool Actuel;
        public string Nom { get { return Version ?? (Origine == "Old" ? "the version before patch 1.1" : Origine == "Old2" ? "the version before patch 1.2" : "version " + Sha.Substring(0, 6)); } }
    }

    class EtatVersion { public string Version, Titre, Conseil; public Niveau Niveau; public Action12 Action; public Etat Secours; public List<Etat> Choix = new List<Etat>(); }

    /// <summary>Ce qui a ete trouve dans le dossier du jeu.</summary>
    class Indices { public string Version, Secours; public bool Solo, Multi, Donnees12, AncienIdentique, DisqueAnglais; public int Marche; }

    class Jeu
    {
        public const string NomExe = "The Gladiators.exe";
        public const string Sha100 = "4364B89CD7BA216AA19621410CAF2F64235FE472973CDAA83A827E78B8A37C70";
        public const string Sha110 = "CE57D9E930561C3B06494025A4E21C0CE457EB0B291AA0225CAD52520E57D84E";   // 1.1 francais
        public const string Sha120 = "043424E5DD6B57B59C5AD2B8236D8796A05B8951AC00C8A8B00FCE45BF717ADC";   // 1.2 francais : verifie le numero de serie plus severement
        public const string ShaAnglais = "7C989AA26393249684095B1F75A260F5F66F55FB3A278B1487A8E189FACAA77B";   // disque anglais, sans patch
        public const string ShaRusse = "CA6DED0785C3F4EB17BF0760C69F29126214C57D85C11C3D70E6F78FAF5BDB58", ShaJaponais = "FF07337D35696AEE2E2ECE9020B17F5E5777B571736ED128787192C4DE37A652";   // Russobit-M 2003 (1.2.0), Natsume 2003
        const string Desinstallation = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\The Gladiators_is1";

        public readonly string Dossier, Reserve, Originaux;
        public readonly bool Inscriptible;
        public string Exe { get { return Path.Combine(Dossier, NomExe); } }
        public string FichierReglages { get { return Path.Combine(Reserve, "reglages.ini"); } }

        public Jeu(string dossier)
        {
            Dossier = Path.GetFullPath(dossier).TrimEnd('\\');
            Reserve = Path.Combine(Dossier, "_GladiatorsPlus");
            Originaux = Path.Combine(Reserve, "originaux");
            Inscriptible = PeutEcrire(Dossier);
            if (!Inscriptible) return;
            Directory.CreateDirectory(Originaux);
            Journal.Ouvrir(Path.Combine(Reserve, "log.txt"));
            Journal.Note("Gladiators Plus v{0} - game: {1}", MiseAJour.VersionTexte, Dossier);
        }

        // ------------------------------------------------------------------ recherche

        static string Memoire { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"GladiatorsPlus\dossier.txt"); } }

        public static void Retenir(string dossier)
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(Memoire)); File.WriteAllText(Memoire, dossier); } catch { }
        }

        public static string Trouver()
        {
            var l = new List<string> { AppDomain.CurrentDomain.BaseDirectory, Environment.CurrentDirectory };
            try { if (File.Exists(Memoire)) l.Add(File.ReadAllText(Memoire).Trim()); } catch { }
            l.Add(@"C:\Jeux\The Gladiators"); l.Add(@"C:\Games\The Gladiators");   // une copie jouable passe avant Program Files
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32)) using (var k = b.OpenSubKey(Desinstallation))
                    if (k != null) l.Add(k.GetValue("InstallLocation") as string);
            }
            catch { }
            l.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "The Gladiators"));
            foreach (var d in l)
                try { if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, NomExe))) return Path.GetFullPath(d); } catch { }
            return null;
        }

        public static bool PeutEcrire(string dossier)
        {
            string f = Path.Combine(dossier, "gladiators-plus-" + Guid.NewGuid().ToString("N") + ".tmp");
            try { using (new FileStream(f, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose)) { } return true; }
            catch { return false; }
        }

        /// <summary>Destination proposee d'office : C:\Jeux s'il existe, sinon C:\Games ; jamais un dossier deja occupe.</summary>
        public static string Destination(string racine)
        {
            string b = Path.Combine(racine, Directory.Exists(Path.Combine(racine, "Jeux")) ? "Jeux" : "Games"), d = Path.Combine(b, "The Gladiators");
            for (int i = 2; Directory.Exists(d) && Directory.EnumerateFileSystemEntries(d).Any(); i++) d = Path.Combine(b, "The Gladiators " + i);
            return d;
        }

        /// <summary>Copie le jeu dans un dossier vide ou absent. L'installation d'origine n'est pas touchee.</summary>
        public void CopierVers(string cible, Action<int> avance)
        {
            cible = Path.GetFullPath(cible).TrimEnd('\\');
            if ((cible + "\\").StartsWith(Dossier + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("The game is already there. Choose another place, for example C:\\Games.");
            if (Directory.Exists(cible) && Directory.EnumerateFileSystemEntries(cible).Any()) throw new InvalidOperationException("\"" + cible + "\" already exists and is not empty.");
            // sans le desinstalleur : lance depuis la copie, il supprimerait l'installation d'origine
            var src = Directory.GetFiles(Dossier, "*", SearchOption.AllDirectories).Where(f => !Path.GetFileName(f).StartsWith("unins000.", StringComparison.OrdinalIgnoreCase)).ToArray();
            long total = src.Sum(f => new FileInfo(f).Length), fait = 0;
            if (new DriveInfo(Path.GetPathRoot(cible)).AvailableFreeSpace < total + (64L << 20)) throw new InvalidOperationException("Not enough free space on this drive.");
            var t = new byte[1 << 20];
            // copie sous un nom provisoire, renommee a la fin : une copie interrompue n'est jamais prise pour le jeu
            string temp = cible + ".gladiators-plus-copy";
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            try { Directory.CreateDirectory(temp); }
            catch (UnauthorizedAccessException) { throw new InvalidOperationException("Windows does not allow writing in \"" + Path.GetDirectoryName(cible) + "\". Choose another place, for example C:\\Games."); }
            foreach (var f in src)
            {
                string c = Path.Combine(temp, f.Substring(Dossier.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(c));
                using (var e = File.OpenRead(f)) using (var s = File.Create(c))
                    for (int n; (n = e.Read(t, 0, t.Length)) > 0; ) { s.Write(t, 0, n); fait += n; avance((int)(fait * 100 / Math.Max(1, total))); }
            }
            if (Directory.Exists(cible)) Directory.Delete(cible);   // vide, verifie plus haut
            Directory.Move(temp, cible);
        }

        // ------------------------------------------------------------------ version

        public string ShaExe() { return Sha256(Exe); }

        string Patch(int n) { return Path.Combine(Dossier, "DataZPatch00" + n + ".dat"); }

        // Une version du jeu = son exe + ses fichiers DataZPatch*.dat (un fichier de trop fait planter les versions plus anciennes).
        // Le lanceur garde chaque version rencontree dans _GladiatorsPlus\versions, donc on peut toujours revenir en arriere.

        string Versions { get { return Path.Combine(Reserve, "versions"); } }
        string Range(string donnee) { var p = donnee.Split(':'); return Path.Combine(Versions, "donnees", p[1] + "_" + p[0]); }

        /// <summary>Donnees de patch presentes, sous la forme "nom:taille".</summary>
        string[] DonneesPresentes()
        {
            return Directory.GetFiles(Dossier, "DataZPatch*.dat").Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        string VersionDe(string sha, Reglages r)
        {
            if (sha == Sha100) return "1.0.0"; if (sha == Sha110) return "1.1.0"; if (sha == Sha120 || sha == ShaRusse) return "1.2.0";
            return r.VersionApprise.StartsWith(sha + "=", StringComparison.OrdinalIgnoreCase) ? r.VersionApprise.Substring(sha.Length + 1) : null;
        }

        /// <summary>Garde l'exe actuel et note ses donnees. marche : 1 = a deja demarre ici, -1 = s'est arrete au demarrage, 0 = pas encore essaye.</summary>
        public void Memoriser(Reglages r, int marche = 0)
        {
            if (!Inscriptible) return;
            string sha = ShaExe(), d = Path.Combine(Versions, sha.Substring(0, 16)), exe = Path.Combine(d, NomExe);
            var donnees = DonneesPresentes(); var e = Sauvees().FirstOrDefault(x => x.Sha == sha);
            string v = VersionDe(sha, r) ?? (e != null ? e.Version : null);
            // un demarrage reussi n'est jamais oublie, sauf si les donnees ont change depuis
            bool memes = e != null && e.Donnees.SequenceEqual(donnees);
            if (memes && (marche == 0 || marche == e.Marche) && v == e.Version) return;
            if (marche == 0 && e != null) { if (!memes && e.Marche > 0) return; marche = memes ? e.Marche : 0; }
            Directory.CreateDirectory(d);
            if (!File.Exists(exe)) { File.Copy(Exe, exe + ".tmp", true); File.Move(exe + ".tmp", exe); }
            File.WriteAllLines(Path.Combine(d, "version.txt"), new[] { sha, v ?? "", marche.ToString(), string.Join("|", donnees) });
            if (e == null) Journal.Note("Version {0} saved: you can come back to it from the launcher", v ?? sha.Substring(0, 8));
        }

        List<Etat> Sauvees()
        {
            var l = new List<Etat>();
            if (!Directory.Exists(Versions)) return l;
            foreach (var f in Directory.GetFiles(Versions, "version.txt", SearchOption.AllDirectories))
                try
                {
                    var t = File.ReadAllLines(f); string exe = Path.Combine(Path.GetDirectoryName(f), NomExe);
                    if (File.Exists(exe)) l.Add(new Etat { Sha = t[0], Version = t[1] == "" ? null : t[1], Marche = int.Parse(t[2]), Donnees = t[3].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), Exe = exe });
                }
                catch (Exception x) { Journal.Note("Saved version ignored ({0}): {1}", f, x.Message); }
            return l;
        }

        /// <summary>Versions vers lesquelles on peut passer : celles gardees ici, et les exe que les patchs officiels laissent dans Old (1.0) et Old2 (1.1).
        /// La version actuelle en fait partie. De la plus recente a la plus ancienne.</summary>
        public List<Etat> Disponibles(Reglages r)
        {
            var l = Sauvees(); string actuel = ShaExe(); var presentes = DonneesPresentes();
            foreach (var o in new[] { "Old2", "Old" })
            {
                string exe = Path.Combine(Dossier, o, NomExe); if (!File.Exists(exe)) continue;
                string sha = Sha256(exe); if (l.Any(x => x.Sha == sha)) continue;
                string v = VersionDe(sha, r); bool avant11 = v == null ? o == "Old" : v.StartsWith("1.0");
                // la 1.1 utilise 001 et 002, la 1.0 aucun
                l.Add(new Etat { Sha = sha, Version = v, Exe = exe, Origine = o, Donnees = avant11 ? new string[0] : presentes.Concat(Rangees()).Where(x => x.StartsWith("DataZPatch001", StringComparison.OrdinalIgnoreCase) || x.StartsWith("DataZPatch002", StringComparison.OrdinalIgnoreCase)).Distinct().ToArray() });
            }
            foreach (var e in l) e.Actuel = e.Sha == actuel;
            return l.Where(e => e.Actuel || e.Donnees.All(x => presentes.Contains(x) || File.Exists(Range(x)))).OrderByDescending(e => Numero(e.Version)).ToList();
        }

        string[] Rangees()
        {
            string d = Path.Combine(Versions, "donnees"); if (!Directory.Exists(d)) return new string[0];
            return Directory.GetFiles(d).Select(f => Path.GetFileName(f)).Where(n => n.IndexOf('_') > 0).Select(n => n.Substring(n.IndexOf('_') + 1) + ":" + n.Substring(0, n.IndexOf('_'))).ToArray();
        }

        static System.Version Numero(string v) { System.Version n; return v != null && System.Version.TryParse(v, out n) ? n : new System.Version(0, 0); }

        /// <summary>Version de secours : de preference une version qui a deja demarre ici, sinon la plus recente parmi les plus anciennes.</summary>
        public static Etat Secours(List<Etat> l, string versionActuelle)
        {
            var autres = l.Where(e => !e.Actuel && e.Marche >= 0).ToList();
            return autres.FirstOrDefault(e => e.Marche > 0) ?? autres.FirstOrDefault(e => versionActuelle == null || Numero(e.Version) < Numero(versionActuelle));
        }

        public EtatVersion Version(Reglages r)
        {
            string sha = ShaExe(), v = VersionDe(sha, r), old2 = Path.Combine(Dossier, "Old2", NomExe);
            var l = Disponibles(r); var a = l.FirstOrDefault(e => e.Actuel); var s = Secours(l, v);
            var i = new Indices
            {
                Version = v ?? (a != null ? a.Version : null), DisqueAnglais = sha == ShaAnglais, Solo = File.Exists(Patch(1)), Multi = File.Exists(Patch(2)), Donnees12 = File.Exists(Patch(3)),
                AncienIdentique = File.Exists(old2) && Sha256(old2) == sha, Marche = a != null && a.Donnees.SequenceEqual(DonneesPresentes()) ? a.Marche : 0, Secours = s != null ? s.Nom : null,
            };
            var j = Juger(i); j.Secours = s; j.Choix = l; if (j.Action != Action12.Reparer) Edition(j, sha, i.Marche); return j;
        }

        /// <summary>Editions russe et japonaise : elles ne se patchent pas, et leur numero a sa propre origine.</summary>
        public static void Edition(EtatVersion e, string sha, int marche)
        {
            if (sha != ShaRusse && sha != ShaJaponais) return;
            bool ru = sha == ShaRusse; e.Titre = (ru ? "Russian edition 1.2.0" : "Japanese edition" + (e.Version != null ? " " + e.Version : "")) + (marche < 0 ? " did not start" : "");
            if (marche < 0) { if (e.Secours == null) e.Conseil = ru ? "Its serial number comes from its own disc: use INSTALL FROM CD again. Details: FILES AND LOG." : "It needs a Japanese number: see the sticker on the back of its manual."; return; }
            e.Action = Action12.Aucune; e.Niveau = ru || marche > 0 ? Niveau.Bon : Niveau.Conseil;
            e.Conseil = ru ? "Good to play. Its serial number comes from its own disc." : marche > 0 ? "Good to play: it already started on this PC." : "You can play. It needs a Japanese number: see the sticker on the back of its manual.";
        }

        /// <summary>Etat et conseil dans chaque situation. Donnees des patchs : 001 = 1.1 solo, 002 = 1.1 multijoueur, 003 = 1.2.</summary>
        public static EtatVersion Juger(Indices i)
        {
            System.Version n; if (i.Version == null || !System.Version.TryParse(i.Version, out n)) n = null;
            var v12 = new System.Version(1, 2); string v = i.Version;
            var e = new EtatVersion { Version = v, Niveau = Niveau.Conseil };
            string retour = i.Secours == null ? null : "One click brings back " + i.Secours + ". Nothing is deleted.";
            // un exe 1.2 d'une autre langue n'est pas repertorie, et il peut planter avant d'afficher sa version : on se fie a ses donnees
            bool reste = i.Donnees12 && i.Marche <= 0 && (n != null ? n < v12 : i.AncienIdentique), est12 = n != null ? n >= v12 : i.Donnees12;
            string nom = n != null ? "Version " + v : est12 ? "Version 1.2 (unlisted)" : i.DisqueAnglais ? "English disc version" : "Unlisted version";
            if (reste)
            {
                e.Titre = "1.2 file left over"; e.Action = Action12.Reparer;
                e.Conseil = "DataZPatch003.dat belongs to 1.2 and makes older versions crash. One click moves it aside.";
            }
            else if (i.Marche < 0)
            {
                e.Titre = nom + " did not start"; if (retour != null) e.Action = Action12.Revenir;
                e.Conseil = retour ?? "No other version was found here. If it refused your serial number, check it against your box. Otherwise, see FILES AND LOG.";
            }
            else if (est12)
            {
                e.Titre = nom;
                if (i.Marche > 0) { e.Niveau = Niveau.Bon; e.Conseil = "Good to play: it already started on this PC."; }
                else if (retour != null) { e.Action = Action12.Revenir; e.Conseil = "Not tried here yet. 1.2 refuses some serial numbers: if so, one click brings back " + i.Secours + "."; }
                else e.Conseil = "Not tried here yet. If it crashes at startup, 1.2 refused your serial number: install the game again, then only the 1.1 Multiplayer patch.";
            }
            else if (n == null)
            {
                e.Niveau = Niveau.Inconnu; e.Titre = nom;
                e.Conseil = i.Marche > 0 ? "Good to play: it already started on this PC."
                    : i.DisqueAnglais ? "You can play. If it crashes at startup, it refused your serial number: install it with the one from your English box."
                    : "The version will be read from the game's own start window at the next launch. You can play.";
            }
            else if (n < new System.Version(1, 1))
            {
                e.Titre = nom;
                e.Conseil = "Good to play. This version is saved: if you install a patch, you can come back to it here.";
            }
            else
            {
                e.Titre = nom + (i.Multi ? "" : i.Solo ? " (single player patch only)" : " (patch data missing)");
                e.Conseil = !i.Solo ? "DataZPatch001.dat is missing: install the 1.1 Multiplayer patch again."
                    : !i.Multi ? "Fine for single player. For multiplayer, install the 1.1 Multiplayer patch as well."
                    : "Good to play. 1.2 refuses some serial numbers. If you try it, you can come back to this version here.";
                if (i.Solo && i.Multi) e.Niveau = Niveau.Bon;
            }
            return e;
        }

        /// <summary>Met de cote les donnees qui ne sont pas voulues et remet celles qui manquent. Note chaque deplacement pour pouvoir l'annuler.</summary>
        void Accorder(string[] voulues, List<string[]> faits)
        {
            Action<string, string> bouger = (de, vers) =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(vers));
                if (File.Exists(vers)) File.Delete(vers);   // meme nom et meme taille : deja rangee
                File.Move(de, vers); faits.Add(new[] { de, vers });
            };
            foreach (var x in DonneesPresentes().Except(voulues)) bouger(Path.Combine(Dossier, x.Split(':')[0]), Range(x));
            foreach (var x in voulues.Except(DonneesPresentes())) bouger(Range(x), Path.Combine(Dossier, x.Split(':')[0]));
        }

        static void Annuler(List<string[]> faits)
        {
            for (int i = faits.Count - 1; i >= 0; i--) if (File.Exists(faits[i][1]) && !File.Exists(faits[i][0])) File.Move(faits[i][1], faits[i][0]);
        }

        /// <summary>Passe a une autre version. La version actuelle est gardee d'abord ; si une etape echoue, tout revient comme avant.</summary>
        public void Passer(Etat e, Reglages r)
        {
            if (EnCours()) throw new InvalidOperationException("Close the game first.");
            if (e == null || !File.Exists(e.Exe)) throw new InvalidOperationException("This version is no longer available.");
            Memoriser(r);
            string garde = Path.Combine(Versions, ShaExe().Substring(0, 16), NomExe), neuf = Exe + ".tmp"; var faits = new List<string[]>();
            if (!File.Exists(garde) || Sha256(garde) != ShaExe()) throw new IOException("The current version could not be saved. Nothing was changed.");
            try
            {
                File.Copy(e.Exe, neuf, true);
                if (Sha256(neuf) != e.Sha) throw new IOException("The saved program is damaged. Nothing was changed.");
                // si le PC s'eteint pendant le changement, Reprendre() le termine au prochain demarrage
                File.WriteAllLines(Passage, new[] { e.Sha, string.Join("|", e.Donnees) });
                Accorder(e.Donnees, faits);
                File.Replace(neuf, Exe, null);
                File.Delete(Passage);
            }
            catch
            {
                if (!File.Exists(Exe)) File.Copy(garde, Exe);
                Annuler(faits); if (File.Exists(neuf)) File.Delete(neuf); if (File.Exists(Passage)) File.Delete(Passage);
                throw;
            }
            Journal.Note("Now on {0}", e.Nom);
        }

        string Passage { get { return Path.Combine(Reserve, "passage.txt"); } }

        /// <summary>Termine un changement de version interrompu (coupure de courant, lanceur ferme de force).</summary>
        public void Reprendre()
        {
            if (!Inscriptible || !File.Exists(Passage) || EnCours()) return;
            var t = File.ReadAllLines(Passage); string neuf = Exe + ".tmp";
            if (t.Length >= 2)
            {
                if (File.Exists(neuf) && Sha256(neuf) == t[0]) { if (File.Exists(Exe)) File.Replace(neuf, Exe, null); else File.Move(neuf, Exe); }
                if (File.Exists(Exe) && ShaExe() == t[0]) Accorder(t[1].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), new List<string[]>());
                Journal.Note("Interrupted version change completed");
            }
            File.Delete(Passage);
        }

        /// <summary>Retire le fichier de la 1.2 oublie apres un retour fait a la main.</summary>
        public void Reparer()
        {
            if (EnCours()) throw new InvalidOperationException("Close the game first.");
            var faits = new List<string[]>();
            try { Accorder(DonneesPresentes().Where(x => !x.StartsWith("DataZPatch003", StringComparison.OrdinalIgnoreCase)).ToArray(), faits); }
            catch { Annuler(faits); throw; }
            Journal.Note("DataZPatch003.dat set aside");
        }

        // ------------------------------------------------------------------ d3drm.dll (fourni a cote du lanceur) et dgVoodoo (telecharge)

        const string UrlDgVoodoo = "https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.87.5/dgVoodoo2_87_5.zip";
        const string ShaDgVoodoo = "5FFDE6927F7355CA3FDD5D785B581256A8E6539FA13E395A891ADE6BA1040850";

        /// <summary>Notre d3drm.dll (source : tiers\d3drm) est un fichier visible du ZIP, dans "game-files" a cote du lanceur.</summary>
        public const string ShaD3drm = "950D0E8FF160934E02120520CCF3C9290AE8375C5B07A70E6A2533E7601EB8C6";
        public static string D3drmFournie = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"game-files\d3drm.dll");

        /// <summary>Met de cote un fichier qui n'est pas au lanceur, sans jamais ecraser une copie precedente.</summary>
        void MettreDeCote(string f)
        {
            string dest = Path.Combine(Originaux, Path.GetFileName(f)); int i = 1;
            while (File.Exists(dest)) dest = Path.Combine(Originaux, Path.GetFileNameWithoutExtension(f) + "." + i++ + Path.GetExtension(f));
            File.Move(f, dest);
            Journal.Note("{0} was already there: moved to {1}", Path.GetFileName(f), dest.Substring(Dossier.Length + 1));
        }

        public void InstallerD3drm()
        {
            string f = Path.Combine(Dossier, "d3drm.dll"), neuf = f + ".tmp"; bool ancienne = false;
            if (File.Exists(f))
            {
                if (Sha256(f) == ShaD3drm) return;
                ancienne = EstNotreD3drm(f);
            }
            if (!File.Exists(D3drmFournie))
            {
                // lanceur remplace seul dans une installation existante : la DLL deja en place convient
                if (ancienne) { Journal.Note("game-files\\d3drm.dll not found next to the launcher: the one already in the game folder is kept"); return; }
                throw new InvalidOperationException("d3drm.dll is missing. Extract the whole ZIP, then start GladiatorsPlus.exe from that folder.");
            }
            File.Copy(D3drmFournie, neuf, true);
            if (Sha256(neuf) != ShaD3drm) { File.Delete(neuf); throw new InvalidOperationException("d3drm.dll is damaged or from another version. Extract the whole ZIP again."); }
            // une ancienne version de notre DLL est simplement remplacee
            if (ancienne) File.Delete(f); else if (File.Exists(f)) MettreDeCote(f);
            File.Move(neuf, f);
            Journal.Note("Gladiators Plus d3drm.dll installed");
        }

        /// <summary>null si notre d3drm.dll est en place, sinon ce qui ne va pas.</summary>
        public string EtatD3drm()
        {
            string f = Path.Combine(Dossier, "d3drm.dll"); if (File.Exists(f) && (Sha256(f) == ShaD3drm || !File.Exists(D3drmFournie) && EstNotreD3drm(f))) return null;
            if (!File.Exists(D3drmFournie)) return "game-files\\d3drm.dll is missing. Extract the whole ZIP again.";
            return File.Exists(f) ? "Another version is in the game folder. REPAIR replaces it." : "Not here yet. REPAIR adds it, and so does playing.";
        }

        static bool EstNotreD3drm(string f) { return Encoding.ASCII.GetString(File.ReadAllBytes(f)).Contains("GladiatorsPlus-tas-"); }

        static bool EstDgVoodoo(string f)
        {
            return File.Exists(f) && (FileVersionInfo.GetVersionInfo(f).ProductName ?? "").IndexOf("dgVoodoo", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public bool DgVoodooPresent { get { return EstDgVoodoo(Path.Combine(Dossier, "D3D8.dll")) && File.Exists(Path.Combine(Dossier, "dgVoodoo.conf")); } }

        public void InstallerDgVoodoo(Action<string> statut)
        {
            string dll = Path.Combine(Dossier, "D3D8.dll"), conf = Path.Combine(Dossier, "dgVoodoo.conf");
            if (DgVoodooPresent) { Journal.Note("dgVoodoo {0} found", FileVersionInfo.GetVersionInfo(dll).ProductVersion); return; }
            string zip = Path.Combine(Reserve, "dgVoodoo2_87_5.zip"), part = zip + ".part";
            if (!File.Exists(zip) || Sha256(zip) != ShaDgVoodoo)
            {
                statut("Downloading dgVoodoo 2.87.5…");
                Journal.Note("Downloading {0}", UrlDgVoodoo);
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
                using (var wc = new WebClient()) { wc.Headers[HttpRequestHeader.UserAgent] = "GladiatorsPlus/" + MiseAJour.VersionTexte; wc.DownloadFile(UrlDgVoodoo, part); }
                if (Sha256(part) != ShaDgVoodoo) { File.Delete(part); throw new InvalidOperationException("The downloaded dgVoodoo does not match the expected SHA-256. Nothing was installed."); }
                if (File.Exists(zip)) File.Delete(zip);
                File.Move(part, zip);
            }
            // un D3D8.dll etranger (ENB...) est mis de cote ; la DLL et sa configuration doivent etre de la meme version
            if (File.Exists(dll)) MettreDeCote(dll);
            if (File.Exists(conf)) MettreDeCote(conf);
            using (var z = ZipFile.OpenRead(zip)) { Extraire(z, "dgVoodoo.conf", conf); Extraire(z, "MS/x86/D3D8.dll", dll); }
            Journal.Note("dgVoodoo 2.87.5 (by Dege) installed from the official release");
        }

        static void Extraire(ZipArchive z, string entree, string cible)
        {
            var e = z.Entries.FirstOrDefault(x => string.Equals(x.FullName.Replace('\\', '/'), entree, StringComparison.OrdinalIgnoreCase));
            if (e == null) throw new InvalidOperationException("Incomplete dgVoodoo archive: " + entree);
            e.ExtractToFile(cible, true);
        }

        static string Sha256(string f)
        {
            using (var s = SHA256.Create()) using (var fs = File.OpenRead(f)) return BitConverter.ToString(s.ComputeHash(fs)).Replace("-", "");
        }

        /// <summary>Remplace "cle = valeur" dans la section donnee seulement (ajoute la cle si absente). Une valeur invalide
        /// dans une autre section (VideoCard existe aussi dans [Glide]) ferait rejeter tout le fichier par dgVoodoo.</summary>
        public static void Poser(List<string> l, string section, string cle, string valeur)
        {
            int debut = l.FindIndex(x => x.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (debut < 0) { l.Add(""); l.Add("[" + section + "]"); debut = l.Count - 1; }
            int fin = l.FindIndex(debut + 1, x => x.TrimStart().StartsWith("[")); if (fin < 0) fin = l.Count;
            var re = new Regex(@"^\s*" + Regex.Escape(cle) + @"\s*=", RegexOptions.IgnoreCase);
            for (int i = debut + 1; i < fin; i++) if (re.IsMatch(l[i])) { l[i] = l[i].Substring(0, l[i].IndexOf('=') + 1) + " " + valeur; return; }
            while (fin > debut + 1 && l[fin - 1].Trim() == "") fin--;
            l.Insert(fin, cle.PadRight(36) + " = " + valeur);
        }

        public void EcrireConf(Reglages r)
        {
            string f = Path.Combine(Dossier, "dgVoodoo.conf");
            var l = File.ReadAllLines(f).ToList();
            bool fenetre = r.Affichage == "fenetre";
            Poser(l, "General", "OutputAPI", "d3d11_fl11_0");
            Poser(l, "General", "FullScreenMode", r.Affichage == "exclusif" ? "true" : "false");
            Poser(l, "General", "ScalingMode", "stretched_ar");
            Poser(l, "GeneralExt", "WindowedAttributes", fenetre ? "" : "borderless, fullscreensize");
            Poser(l, "GeneralExt", "FPSLimit", r.FpsMax.ToString());
            Poser(l, "DirectX", "VideoCard", "internal3D");
            Poser(l, "DirectX", "VRAM", "256");   // le jeu lit la memoire video en 32 bits signes : au-dela de 2 Go elle devient negative
            Poser(l, "DirectX", "Resolution", r.Rendu);
            Poser(l, "DirectX", "Antialiasing", r.Antialiasing);
            Poser(l, "DirectX", "Filtering", r.Anisotrope > 1 ? r.Anisotrope.ToString() : "appdriven");
            Poser(l, "DirectX", "ForceVerticalSync", r.VSync ? "true" : "false");
            Poser(l, "DirectX", "AppControlledScreenMode", "false");
            Poser(l, "DirectX", "dgVoodooWatermark", "false");
            File.WriteAllLines(f, l.ToArray());
            Journal.Note("dgVoodoo.conf: {0}, rendering {1}, antialiasing {2}, anisotropic {3}x, {4}, V-Sync {5}",
                r.Affichage == "bordure" ? "borderless" : r.Affichage == "exclusif" ? "exclusive full screen" : "window", r.Rendu == "unforced" ? "game resolution" : r.Rendu,
                r.Antialiasing, r.Anisotrope, r.FpsMax > 0 ? r.FpsMax + " FPS" : "no FPS limit", r.VSync ? "on" : "off");
        }

        /// <summary>DirectPlay (composant facultatif de Windows), necessaire au demarrage du jeu.</summary>
        public static bool DirectPlayPresent { get { return File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "dpnet.dll")); } }

        /// <summary>Retire ce que le lanceur a ajoute et remet les fichiers mis de cote.</summary>
        public void Restaurer()
        {
            if (EnCours()) throw new InvalidOperationException("Close the game first.");
            foreach (var n in new[] { "d3drm.dll", "D3D8.dll", "dgVoodoo.conf" })
            {
                string f = Path.Combine(Dossier, n), o = Path.Combine(Originaux, n);
                bool aNous = !File.Exists(f) || n == "dgVoodoo.conf" || (n == "D3D8.dll" ? EstDgVoodoo(f) : EstNotreD3drm(f));
                if (!aNous) continue;
                if (File.Exists(f)) File.Delete(f);
                if (File.Exists(o)) File.Move(o, f);
            }
            Journal.Note("Added files removed, previous files restored");
        }

        // ------------------------------------------------------------------ lancement

        public static bool EnCours() { return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(NomExe)).Length > 0; }

        /// <summary>Options lues par d3drm.dll : P = plein ecran sans bordure des la premiere image, C = curseur sans halo ; m et t = correctif memoire ou ecran noir coupe.</summary>
        public static string Environnement(Reglages r) { return (r.Affichage == "bordure" ? "P" : "") + (r.CurseurNet ? "C" : "") + (r.CorrectifMemoire ? "" : "m") + (r.CorrectifEcranNoir ? "" : "t"); }

        public static string Arguments(Reglages r)
        {
            var a = new List<string>();
            if (r.PasserIntro) a.Add("-NoIntro");
            if (r.Affichage == "fenetre") a.Add("-UseWindow");
            return string.Join(" ", a.ToArray());
        }

        public void Preparer(Reglages r, Action<string> statut)
        {
            statut("Preparing the game folder…");
            InstallerDgVoodoo(statut);
            InstallerD3drm();
            EcrireConf(r);
        }

        public Process Lancer(Reglages r)
        {
            var i = new ProcessStartInfo(Exe, Arguments(r)) { WorkingDirectory = Dossier, UseShellExecute = false };
            i.EnvironmentVariables["GLADIATORSPLUS"] = Environnement(r);
            var p = Process.Start(i);
            Journal.Note("Game started (pid {0}) {1}", p.Id, Arguments(r));
            return p;
        }

        /// <summary>Rang du bouton dans la fenetre de demarrage, de haut en bas (0 = lisez-moi). Le texte change avec la langue, pas l'ordre.</summary>
        public static int RangDuMode(string mode) { return mode == "solo" ? 1 : mode == "reseau" ? 2 : mode == "internet" ? 3 : -1; }

        /// <summary>Version anglaise : les boutons sont dessines sur la fenetre (425 de large, un tous les 48 pixels a partir de 216).
        /// Rend le centre du bouton pour la largeur donnee.</summary>
        public static System.Drawing.Point CentreDessine(int rang, int largeur)
        {
            return new System.Drawing.Point(largeur / 2, (int)((216 + 48 * rang + 24) * (long)largeur / 425));
        }

        /// <summary>5 boutons dans la demo (pas d'Internet), 6 ou 7 dans le jeu. Avec moins, la fenetre n'est pas complete ou est inconnue :
        /// on ne clique pas, le joueur choisit lui-meme.</summary>
        public static bool RangValable(int rang, int boutons) { return boutons >= 6 || boutons == 5 && rang <= 2; }

        static bool Choisir(IntPtr f, int rang, bool dessines)
        {
            if (dessines)
            {
                Rect c; GetClientRect(f, out c); if (c.D <= 0) return false;
                var p = CentreDessine(rang, c.D); var l = (IntPtr)(p.Y << 16 | p.X);
                PostMessage(f, 0x201, (IntPtr)1, l); PostMessage(f, 0x202, IntPtr.Zero, l);
                return true;
            }
            var b = new List<KeyValuePair<int, IntPtr>>();
            EnumChildWindows(f, (h, l) => { if (IsWindowVisible(h) && Classe(h) == "TButton") { Rect q; GetWindowRect(h, out q); b.Add(new KeyValuePair<int, IntPtr>(q.H, h)); } return true; }, IntPtr.Zero);
            if (!RangValable(rang, b.Count)) return false;
            b.Sort((x, y) => x.Key.CompareTo(y.Key));
            PostMessage(b[rang].Value, 0xF5, IntPtr.Zero, IntPtr.Zero);
            return true;
        }

        /// <summary>Suit le demarrage : lit la version dans le titre de la fenetre de demarrage, clique le mode choisi,
        /// note l'etat des correctifs. Rend quand la fenetre de jeu est ouverte, au bout de 30 s ou si le jeu se ferme.</summary>
        public void Suivre(Process p, Reglages r)
        {
            int rang = RangDuMode(r.Mode); bool versionLue = false; NumeroRefuse = Demarre = false;
            for (int i = 0; i < 150 && !p.WaitForExit(200); i++)
            {
                IntPtr erreur = versionLue ? IntPtr.Zero : FenetreDe(p.Id, "#32770");
                if (erreur != IntPtr.Zero && (EstRefus(TexteDe(erreur)) || (TexteDe(erreur).Contains("EAccessViolation") && ShaExe() == ShaJaponais)))
                {
                    NumeroRefuse = true;
                    Journal.Note("Stopped before the start window (access violation): this version probably refused the serial number");
                    try { p.Kill(); p.WaitForExit(3000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                    return;
                }
                IntPtr f = FenetreDe(p.Id, "TfmDelphiStartWindow"); bool dessines = f == IntPtr.Zero;
                // boutons dessines, meme disposition : anglais (_VersionUS), russe et sans doute japonais (_Unicode)
                if (dessines) f = FenetreDe(p.Id, "TfmDelphiStartWindow_VersionUS");
                if (f == IntPtr.Zero) f = FenetreDe(p.Id, "TfmDelphiStartWindow_Unicode");
                if (f != IntPtr.Zero)
                {
                    if (!versionLue)
                    {
                        versionLue = true;
                        Demarre = true;
                        var m = Regex.Match(Titre(f), @"\((\d+(\.\d+)+)\)");
                        if (m.Success)
                        {
                            Journal.Note("Version shown by the game: {0}", m.Groups[1].Value);
                            string v = ShaExe() + "=" + m.Groups[1].Value;
                            if (r.VersionApprise != v) { r.VersionApprise = v; r.Enregistrer(FichierReglages); }
                        }
                        Journal.Note("Unofficial patch - random crash fix: {0}; black screen fix: {1}; clean cursor: {3}; display hook: {2}", !r.CorrectifMemoire ? "off (your choice)" : EtatDll("tas", p.Id) == 1 ? "on" : "NOT APPLIED (" + EtatDll("tas", p.Id) + ")",
                            !r.CorrectifEcranNoir ? "off (your choice)" : EtatDll("titres", p.Id) > 0 ? "on" : "NOT APPLIED", r.Affichage != "bordure" && !r.CurseurNet ? "not needed" : EtatDll("ecran", p.Id) > 0 ? "on" : "NOT APPLIED", r.CurseurNet ? "on" : "off (your choice)");
                    }
                    if (rang >= 0 && Choisir(f, rang, dessines)) { Journal.Note("Mode: {0}{1}", r.Mode == "solo" ? "single player" : r.Mode == "reseau" ? "local network" : "Internet", dessines ? " (drawn buttons)" : ""); rang = -1; }
                }
                IntPtr j = FenetreDe(p.Id, "TfmNewDirectXForm"); if (j == IntPtr.Zero) j = FenetreDe(p.Id, "TfmMainFormReseau"); if (j == IntPtr.Zero) j = FenetreDe(p.Id, "TfmMainFormReseau_Unicode");
                if (j != IntPtr.Zero && f == IntPtr.Zero && versionLue) { Journal.Note("Game window open"); SetForegroundWindow(j); return; }
            }
        }

        /// <summary>Jusqu'a la fin du jeu : en mode sans bordure, secours si d3drm.dll n'a pas pu garder la fenetre a la taille de l'ecran.
        /// dgVoodoo le fait quand le jeu demarre en plein ecran avec le focus ; pas s'il demarre sans focus ou en fenetre.</summary>
        public void Surveiller(Process p, Reglages r)
        {
            int essais = 0, stable = 0; Rect avant = new Rect();
            while (!p.WaitForExit(500))
            {
                if (r.Affichage != "bordure" || essais >= 60) continue;
                IntPtr f = FenetreDe(p.Id, "TfmNewDirectXForm");
                if (f == IntPtr.Zero || IsIconic(f)) { stable = 0; continue; }
                Rect q; GetWindowRect(f, out q); int style = GetWindowLong(f, -16);
                var e = System.Windows.Forms.Screen.FromHandle(f).Bounds;
                if ((style & 0xC40000) == 0 && q.G == e.Left && q.H == e.Top && q.D == e.Right && q.B == e.Bottom) continue;
                // pendant l'initialisation de Direct3D (fenetre de 646x509, puis 1024x768), la redimensionner fait planter le jeu :
                // on attend une taille inchangee depuis 2 s et une fenetre qui repond
                stable = q.G == avant.G && q.H == avant.H && q.D == avant.D && q.B == avant.B ? stable + 1 : 0; avant = q;
                IntPtr rep;
                if (stable < 4 || SendMessageTimeout(f, 0, IntPtr.Zero, IntPtr.Zero, 2, 200, out rep) == IntPtr.Zero) continue;
                stable = 0;
                SetWindowLong(f, -16, (style & ~0xCF0000) | unchecked((int)0x80000000));
                SetWindowPos(f, IntPtr.Zero, e.Left, e.Top, e.Width, e.Height, 0x4034);   // sans activer ni changer l'ordre, asynchrone
                if (essais++ < 5) Journal.Note("Window {0}x{1} resized to {2}x{3}", q.D - q.G, q.B - q.H, e.Width, e.Height);
            }
        }

        struct Rect { public int G, H, D, B; }
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Rect r);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);

        /// <summary>Etat publie par d3drm.dll dans le nom d'un evenement ; -1 s'il n'y en a pas.</summary>
        static int EtatDll(string quoi, int pid)
        {
            for (int e = 0; e <= 9; e++)
                try { EventWaitHandle.OpenExisting(string.Format("GladiatorsPlus-{0}-{1:X8}-{2}", quoi, pid, e)).Dispose(); return e; }
                catch (WaitHandleCannotBeOpenedException) { }
                catch (UnauthorizedAccessException) { return e; }
            return -1;
        }

        delegate bool Enumeration(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(Enumeration f, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, Enumeration f, IntPtr l);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

        static string Titre(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }

        static IntPtr FenetreDe(int pid, string classe)
        {
            IntPtr r = IntPtr.Zero;
            EnumWindows((h, l) =>
            {
                int q; GetWindowThreadProcessId(h, out q);
                if (q != pid || !IsWindowVisible(h)) return true;
                if (Classe(h) != classe) return true;
                r = h; return false;
            }, IntPtr.Zero);
            return r;
        }

        /// <summary>Vrai si le dernier lancement s'est arrete comme le font la 1.2 et la version anglaise quand elles refusent le numero de serie.
        /// Le controle n'est pas touche : on remplace seulement la boite d'erreur du jeu par une explication.</summary>
        public bool NumeroRefuse { get; private set; }

        /// <summary>Vrai si la fenetre de demarrage du jeu est apparue au dernier lancement.</summary>
        public bool Demarre { get; private set; }

        /// <summary>L'adresse suffit : le reste du message depend de la langue de Windows.</summary>
        public static bool EstRefus(string message) { return message.IndexOf("0040360A", StringComparison.OrdinalIgnoreCase) >= 0; }

        static string TexteDe(IntPtr boite)
        {
            var s = new StringBuilder();
            EnumChildWindows(boite, (h, l) => { s.Append(Titre(h)).Append(' '); return true; }, IntPtr.Zero);
            return s.ToString();
        }

        static string Classe(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }
    }
}
