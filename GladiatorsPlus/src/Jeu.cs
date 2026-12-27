// Gladiators Plus - dossier du jeu : recherche, version, copie hors de Program Files, d3drm.dll, dgVoodoo, lancement.
// Aucun fichier d'origine du jeu n'est modifie : le lanceur ajoute d3drm.dll, D3D8.dll et dgVoodoo.conf a cote de l'exe.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace GladiatorsPlus
{
    enum Niveau { Bon, Conseil, Inconnu }

    /// <summary>Ce que le bouton de la page d'accueil propose : 1.2 vers 1.1, retirer un reste de 1.2, ou remettre la 1.2.</summary>
    enum Action12 { Aucune, Revenir, Reparer, Remettre }

    class EtatVersion { public string Version, Titre, Conseil; public Niveau Niveau; public Action12 Action; }

    /// <summary>Ce qui a ete trouve dans le dossier du jeu.</summary>
    class Indices { public string Version; public bool Solo, Multi, Donnees12, AncienUtilisable, AncienIdentique, Garde12, DisqueAnglais; }

    class Jeu
    {
        public const string NomExe = "The Gladiators.exe";
        public const string Sha100 = "4364B89CD7BA216AA19621410CAF2F64235FE472973CDAA83A827E78B8A37C70";
        public const string Sha110 = "CE57D9E930561C3B06494025A4E21C0CE457EB0B291AA0225CAD52520E57D84E";   // 1.1 francais
        public const string Sha120 = "043424E5DD6B57B59C5AD2B8236D8796A05B8951AC00C8A8B00FCE45BF717ADC";   // 1.2 francais : verifie le numero de serie plus severement
        const string ShaAnglais = "7C989AA26393249684095B1F75A260F5F66F55FB3A278B1487A8E189FACAA77B";   // disque anglais, sans patch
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
        string ExeAncien { get { return Path.Combine(Dossier, "Old2", NomExe); } }        // exe 1.1 garde par le patch 1.2 officiel
        string Garde { get { return Path.Combine(Reserve, "version-1.2"); } }             // fichiers 1.2 mis de cote par Revenir

        public EtatVersion Version(Reglages r)
        {
            string sha = ShaExe(), v = sha == Sha100 ? "1.0.0" : sha == Sha110 ? "1.1.0" : sha == Sha120 ? "1.2.0" : null;
            if (v == null && r.VersionApprise.StartsWith(sha + "=", StringComparison.OrdinalIgnoreCase)) v = r.VersionApprise.Substring(sha.Length + 1);
            string ancien = File.Exists(ExeAncien) ? Sha256(ExeAncien) : null;
            return Juger(new Indices
            {
                Version = v, DisqueAnglais = sha == ShaAnglais, Solo = File.Exists(Patch(1)), Multi = File.Exists(Patch(2)), Donnees12 = File.Exists(Patch(3)),
                AncienIdentique = ancien == sha, AncienUtilisable = ancien != null && ancien != sha && ancien != Sha100 && ancien != Sha120,
                Garde12 = File.Exists(Path.Combine(Garde, NomExe)) && File.Exists(Path.Combine(Garde, "DataZPatch003.dat")),
            });
        }

        /// <summary>Etat et conseil dans chaque situation. Donnees des patchs : 001 = 1.1 solo, 002 = 1.1 multijoueur, 003 = 1.2.</summary>
        public static EtatVersion Juger(Indices i)
        {
            System.Version n; if (i.Version == null || !System.Version.TryParse(i.Version, out n)) n = null;
            var v12 = new System.Version(1, 2); string v = i.Version;
            var e = new EtatVersion { Version = v, Niveau = Niveau.Conseil };
            // un exe 1.2 d'une autre langue n'est pas repertorie, et il peut planter avant d'afficher sa version : on se fie a ses donnees
            bool reste = i.Donnees12 && (n != null ? n < v12 : i.AncienIdentique);
            if (reste)
            {
                e.Titre = "1.2 file left over"; e.Action = Action12.Reparer;
                e.Conseil = "DataZPatch003.dat belongs to 1.2 and makes older versions crash. One click moves it aside.";
            }
            else if (n != null ? n >= v12 : i.Donnees12)
            {
                e.Titre = n != null ? "Version " + v : "Version 1.2 (unlisted)";
                if (i.AncienUtilisable) { e.Action = Action12.Revenir; e.Conseil = "Crash at startup? 1.2 refused your serial number. One click brings back 1.1, and 1.2 is kept aside."; }
                else e.Conseil = "If it crashes at startup, 1.2 refused your serial number. The 1.1 program is not in the Old2 folder: install the game again, then only the 1.1 Multiplayer patch.";
            }
            else if (n == null && i.DisqueAnglais)
            {
                e.Niveau = Niveau.Inconnu; e.Titre = "English disc version";
                e.Conseil = "You can play. If it crashes at startup, it refused your serial number: install it with the one from your English box.";
            }
            else if (n == null)
            {
                e.Niveau = Niveau.Inconnu; e.Titre = "Unlisted version";
                e.Conseil = "The version will be read from the game's own start window at the next launch. You can play.";
            }
            else if (n < new System.Version(1, 1))
            {
                e.Titre = "Version " + v + " (no patch)";
                e.Conseil = "Install the 1.1 Multiplayer patch in your language (it includes the Single Player one). Mission saves made in 1.0 do not load in 1.1.";
            }
            else
            {
                e.Titre = "Version " + v + (i.Multi ? "" : i.Solo ? " (single player patch only)" : " (patch data missing)");
                e.Conseil = !i.Solo ? "DataZPatch001.dat is missing: install the 1.1 Multiplayer patch again."
                    : !i.Multi ? "Fine for single player. For multiplayer, install the 1.1 Multiplayer patch as well."
                    : i.Garde12 ? "Good to play. Your 1.2 files are kept aside."
                    : "Good to play. 1.2 mostly adds online co-op, and it refuses some serial numbers that 1.1 accepts.";
                if (i.Solo && i.Multi) { e.Niveau = Niveau.Bon; if (i.Garde12) e.Action = Action12.Remettre; }
            }
            return e;
        }

        /// <summary>Deplace un fichier sans jamais en ecraser un autre : l'ancien occupant est renomme, ou retire s'il est identique.</summary>
        static void Deplacer(string de, string vers)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(vers));
            if (File.Exists(vers))
            {
                if (Sha256(vers) == Sha256(de)) File.Delete(vers);
                else { int k = 1; while (File.Exists(vers + "." + k)) k++; File.Move(vers, vers + "." + k); }
            }
            File.Move(de, vers);
        }

        /// <summary>1.2 vers 1.1, ou simple retrait du fichier 1.2 oublie. Tout est garde dans version-1.2 ; en cas d'echec, rien ne change.</summary>
        public void Revenir(Reglages r)
        {
            if (EnCours()) throw new InvalidOperationException("Close the game first.");
            var a = Version(r).Action;
            if (a != Action12.Revenir && a != Action12.Reparer) throw new InvalidOperationException("Nothing to change: this is not 1.2, or its 1.1 program is missing.");
            string exe12 = Path.Combine(Garde, NomExe), donnees12 = Path.Combine(Garde, "DataZPatch003.dat"), neuf = Exe + ".tmp";
            bool exeRange = false, donneesRangees = false;
            try
            {
                if (a == Action12.Revenir) { File.Copy(ExeAncien, neuf, true); if (Sha256(neuf) != Sha256(ExeAncien)) throw new IOException("The 1.1 program could not be copied."); }
                if (File.Exists(Patch(3))) { Deplacer(Patch(3), donnees12); donneesRangees = true; }
                if (a == Action12.Revenir) { Deplacer(Exe, exe12); exeRange = true; File.Move(neuf, Exe); }
            }
            catch
            {
                if (exeRange && !File.Exists(Exe)) File.Move(exe12, Exe);
                if (donneesRangees && !File.Exists(Patch(3))) File.Move(donnees12, Patch(3));
                if (File.Exists(neuf)) File.Delete(neuf);
                throw;
            }
            Journal.Note(a == Action12.Revenir ? "Back to 1.1. The 1.2 files are kept in {0}" : "DataZPatch003.dat moved to {0}", Garde.Substring(Dossier.Length + 1));
        }

        /// <summary>Remet la 1.2 mise de cote par Revenir. L'exe 1.1 retourne dans Old2.</summary>
        public void Remettre(Reglages r)
        {
            if (EnCours()) throw new InvalidOperationException("Close the game first.");
            if (Version(r).Action != Action12.Remettre) throw new InvalidOperationException("There are no 1.2 files to put back.");
            string exe12 = Path.Combine(Garde, NomExe), donnees12 = Path.Combine(Garde, "DataZPatch003.dat");
            Deplacer(Exe, ExeAncien);
            try { File.Move(exe12, Exe); File.Move(donnees12, Patch(3)); }
            catch
            {
                if (File.Exists(Exe) && !File.Exists(exe12)) File.Move(Exe, exe12);
                if (!File.Exists(Exe)) File.Copy(ExeAncien, Exe);
                throw;
            }
            Journal.Note("1.2 put back");
        }

        // ------------------------------------------------------------------ d3drm.dll (integre) et dgVoodoo (telecharge)

        const string UrlDgVoodoo = "https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.87.5/dgVoodoo2_87_5.zip";
        const string ShaDgVoodoo = "5FFDE6927F7355CA3FDD5D785B581256A8E6539FA13E395A891ADE6BA1040850";

        public static byte[] D3drmIntegre()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("d3drm.dll"))
            { var b = new byte[s.Length]; int o = 0, n; while ((n = s.Read(b, o, b.Length - o)) > 0) o += n; return b; }
        }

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
            string f = Path.Combine(Dossier, "d3drm.dll"); var b = D3drmIntegre();
            if (File.Exists(f))
            {
                var a = File.ReadAllBytes(f);
                if (a.SequenceEqual(b)) return;
                // une ancienne version de notre DLL est simplement remplacee
                if (Encoding.ASCII.GetString(a).Contains("GladiatorsPlus-tas-")) File.Delete(f); else MettreDeCote(f);
            }
            File.WriteAllBytes(f, b);
            Journal.Note("Gladiators Plus d3drm.dll installed");
        }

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
                bool aNous = !File.Exists(f) || n == "dgVoodoo.conf" || (n == "D3D8.dll" ? EstDgVoodoo(f) : Encoding.ASCII.GetString(File.ReadAllBytes(f)).Contains("GladiatorsPlus-tas-"));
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
            int rang = RangDuMode(r.Mode); bool versionLue = false; NumeroRefuse = false;
            for (int i = 0; i < 150 && !p.WaitForExit(200); i++)
            {
                IntPtr erreur = versionLue ? IntPtr.Zero : FenetreDe(p.Id, "#32770");
                if (erreur != IntPtr.Zero && EstRefus(TexteDe(erreur)))
                {
                    NumeroRefuse = true;
                    Journal.Note("Stopped before the start window (access violation at 0040360A): this version probably refused the serial number");
                    try { p.Kill(); p.WaitForExit(3000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                    return;
                }
                IntPtr f = FenetreDe(p.Id, "TfmDelphiStartWindow"); bool dessines = f == IntPtr.Zero;
                if (dessines) f = FenetreDe(p.Id, "TfmDelphiStartWindow_VersionUS");
                if (f != IntPtr.Zero)
                {
                    if (!versionLue)
                    {
                        versionLue = true;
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
                    if (rang >= 0 && Choisir(f, rang, dessines)) { Journal.Note("Mode: {0}{1}", r.Mode == "solo" ? "single player" : r.Mode == "reseau" ? "local network" : "Internet", dessines ? " (English start window)" : ""); rang = -1; }
                }
                IntPtr j = FenetreDe(p.Id, "TfmNewDirectXForm"); if (j == IntPtr.Zero) j = FenetreDe(p.Id, "TfmMainFormReseau");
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
