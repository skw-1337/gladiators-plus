// Gladiators Plus - copies datees des sauvegardes du joueur, et retour a l'une d'elles.
// Regle : ne jamais perdre une sauvegarde. Une copie est ecrite a part, relue, puis renommee d'un coup ; un retour copie d'abord
// l'etat present, n'efface aucun fichier, et se termine au prochain demarrage s'il a ete interrompu.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace GladiatorsPlus
{
    class Sauvegardes
    {
        public const int Maximum = 20;
        const string EnTete = "Gladiators Plus saves 1", Liste_ = "list.txt", Provisoire = "copying.tmp", Neuf = ".gp-new";

        public class Fichier { public string Nom, Sha; public long Taille; public DateTime Date; }
        public class Copie { public string Nom, Dossier, Raison; public DateTime Date; public List<Fichier> Fichiers; public long Taille { get { return Fichiers.Sum(f => f.Taille); } } }

        readonly string jeu; public readonly string Racine;
        /// <summary>Pour les tests : appele avant chaque etape, pour simuler un disque plein ou une coupure.</summary>
        public Action<string> Etape = x => { };
        public Func<bool> EnCours = Jeu.EnCours;

        public Sauvegardes(string dossierJeu) { jeu = dossierJeu; Racine = Path.Combine(dossierJeu, @"_GladiatorsPlus\saves"); }

        /// <summary>Progression (dataGameStat.dct), options (dataCfg.dct) et parties (.sav, ou qu'elles soient dans le dossier du jeu).</summary>
        IEnumerable<string> Chercher()
        {
            var l = Directory.GetFiles(jeu).Where(f => f.EndsWith(".dct", StringComparison.OrdinalIgnoreCase)).ToList();
            Parties(jeu, 0, l);
            return l.Select(f => f.Substring(jeu.Length + 1)).OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
        }

        void Parties(string d, int niveau, List<string> l)
        {
            l.AddRange(Directory.GetFiles(d).Where(f => f.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)));
            if (niveau < 6) foreach (var s in Directory.GetDirectories(d)) if (niveau > 0 || !Path.GetFileName(s).Equals("_GladiatorsPlus", StringComparison.OrdinalIgnoreCase)) Parties(s, niveau + 1, l);
        }

        public List<Fichier> Presentes()
        {
            return Chercher().Select(n => { var i = new FileInfo(Path.Combine(jeu, n)); return new Fichier { Nom = n, Taille = i.Length, Date = i.LastWriteTimeUtc, Sha = Sha(i.FullName) }; }).ToList();
        }

        static string Sha(string f) { using (var s = SHA256.Create()) using (var e = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) return BitConverter.ToString(s.ComputeHash(e)).Replace("-", ""); }

        public static bool Pareil(List<Fichier> a, List<Fichier> b, bool sansOptions = false)
        {
            Func<List<Fichier>, string> t = l => string.Join("\n", l.Where(f => !sansOptions || !f.Nom.Equals("dataCfg.dct", StringComparison.OrdinalIgnoreCase)).Select(f => f.Nom.ToLowerInvariant() + "|" + f.Sha).OrderBy(x => x, StringComparer.Ordinal).ToArray());
            return t(a) == t(b);
        }

        /// <summary>Copies completes, de la plus recente a la plus ancienne. Un dossier sans liste valable est ignore, jamais efface.</summary>
        public List<Copie> Liste()
        {
            var l = new List<Copie>(); if (!Directory.Exists(Racine)) return l;
            foreach (var d in Directory.GetDirectories(Racine))
            {
                if (d.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var t = File.ReadAllLines(Path.Combine(d, Liste_)); var e = t[0].Split('|');
                    if (e[0] != EnTete || t[t.Length - 1] != "end|" + (t.Length - 2)) continue;
                    var c = new Copie { Nom = Path.GetFileName(d), Dossier = d, Date = new DateTime(long.Parse(e[1])), Raison = e[2], Fichiers = new List<Fichier>() };
                    foreach (var x in t.Skip(1).Take(t.Length - 2))
                    {
                        var p = x.Split('|'); if (Path.IsPathRooted(p[3]) || p[3].Split('\\', '/').Contains("..")) throw new InvalidDataException("unsafe name");
                        c.Fichiers.Add(new Fichier { Sha = p[0], Taille = long.Parse(p[1]), Date = new DateTime(long.Parse(p[2]), DateTimeKind.Utc), Nom = p[3] });
                    }
                    l.Add(c);
                }
                catch (Exception x) { if (x is OutOfMemoryException) throw; Journal.Note("Save copy ignored ({0}): {1}", Path.GetFileName(d), x.Message); }
            }
            return l.OrderByDescending(c => c.Date).ThenByDescending(c => c.Nom, StringComparer.Ordinal).ToList();
        }

        public bool Intacte(Copie c)
        {
            try { return c.Fichiers.All(f => Sha(Path.Combine(c.Dossier, f.Nom)) == f.Sha); }
            catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>Copie un fichier, l'ecrit vraiment sur le disque, puis le relit pour le comparer.</summary>
        void Copier(string de, string vers, Fichier f)
        {
            Etape("copy " + f.Nom);
            Directory.CreateDirectory(Path.GetDirectoryName(vers));
            using (var e = new FileStream(de, FileMode.Open, FileAccess.Read, FileShare.Read)) using (var s = new FileStream(vers, FileMode.Create, FileAccess.Write, FileShare.None)) { e.CopyTo(s); s.Flush(true); }
            if (Sha(vers) != f.Sha) throw new IOException(f.Nom + " could not be copied correctly.");
            File.SetLastWriteTimeUtc(vers, f.Date);
        }

        /// <summary>Copie les sauvegardes si elles ont change depuis la derniere copie (ou toujours, si "toujours"). Rend null s'il n'y avait rien a faire.</summary>
        public Copie Garder(string raison, bool toujours = false, string proteger = null)
        {
            var p = Presentes(); if (p.Count == 0) return null;
            var der = Liste().FirstOrDefault();
            if (!toujours && der != null && Pareil(p, der.Fichiers) && Intacte(der)) return null;
            Directory.CreateDirectory(Racine);
            if (new DriveInfo(Path.GetPathRoot(Racine)).AvailableFreeSpace < p.Sum(f => f.Taille) + (16L << 20)) throw new IOException("There is not enough free space on this drive to copy your saves.");
            string temp = Path.Combine(Racine, Provisoire); if (Directory.Exists(temp)) Directory.Delete(temp, true);
            var date = DateTime.Now; string nom = date.ToString("yyyy-MM-dd HH.mm.ss", System.Globalization.CultureInfo.InvariantCulture), final = nom;
            for (int i = 2; Directory.Exists(Path.Combine(Racine, final)); i++) final = nom + " " + i;
            if (der != null && date <= der.Date) date = der.Date.AddTicks(1);   // horloge reculee : l'ordre reste juste
            try
            {
                Directory.CreateDirectory(temp);
                foreach (var f in p) Copier(Path.Combine(jeu, f.Nom), Path.Combine(temp, f.Nom), f);
                Etape("list");
                var l = new List<string> { EnTete + "|" + date.Ticks + "|" + raison }; l.AddRange(p.Select(f => f.Sha + "|" + f.Taille + "|" + f.Date.Ticks + "|" + f.Nom)); l.Add("end|" + p.Count);
                var o = new UTF8Encoding(false).GetBytes(string.Join("\r\n", l.ToArray()));
                using (var s = new FileStream(Path.Combine(temp, Liste_), FileMode.Create)) { s.Write(o, 0, o.Length); s.Flush(true); }
                Etape("rename");
                Directory.Move(temp, Path.Combine(Racine, final));
            }
            catch { try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { } throw; }
            Journal.Note("Saves copied: {0} file(s)", p.Count);
            var c = new Copie { Nom = final, Dossier = Path.Combine(Racine, final), Date = date, Raison = raison, Fichiers = p };
            try { Alleger(proteger); } catch (Exception x) { if (!(x is IOException || x is UnauthorizedAccessException)) throw; Journal.Note("Old save copy not removed: {0}", x.Message); }
            return c;
        }

        /// <summary>Garde les 20 dernieres. Retire d'abord celles dont une copie plus recente contient la meme progression (le jeu reecrit ses options a chaque partie).</summary>
        void Alleger(string proteger)
        {
            var l = Liste();
            while (l.Count > Maximum)
            {
                var v = Enumerable.Range(1, l.Count - 1).Reverse().Where(i => l[i].Nom != proteger).Select(i => new { C = l[i], Double = l.Take(i).Any(n => Pareil(n.Fichiers, l[i].Fichiers, true)) }).ToList();
                var victime = (v.FirstOrDefault(x => x.Double) ?? v[0]).C;
                // renommee d'abord : une suppression interrompue ne laisse pas une copie incomplete dans la liste
                string t = victime.Dossier + ".tmp"; Directory.Move(victime.Dossier, t); l.Remove(victime); Directory.Delete(t, true);
            }
        }

        string Suivi { get { return Path.Combine(Racine, "restore.txt"); } }

        /// <summary>Revient a une copie. L'etat present est copie avant ; les fichiers plus recents que la copie ne connait pas restent en place.</summary>
        public void Revenir(Copie c)
        {
            if (EnCours()) throw new InvalidOperationException("Close the game first.");
            if (!Intacte(c)) throw new InvalidOperationException("This copy is damaged. Nothing was changed.");
            var avant = Garder("Before going back", true, c.Nom);
            var o = new UTF8Encoding(false).GetBytes(c.Nom + "\r\n" + (avant == null ? "" : avant.Nom) + "\r\nend");
            using (var s = new FileStream(Suivi, FileMode.Create)) { s.Write(o, 0, o.Length); s.Flush(true); }
            try { Poser(c); File.Delete(Suivi); }
            catch
            {
                // si remettre l'etat d'avant echoue aussi, le suivi reste : Reprendre() s'en charge au prochain demarrage
                if (avant != null) { try { Poser(avant); File.Delete(Suivi); } catch (Exception x) { Journal.Note("Saves: will be completed at the next start ({0})", x.Message); } }
                throw;
            }
            Journal.Note("Saves: back to the copy of {0}", c.Nom);
        }

        /// <summary>Prepare tous les fichiers a cote des vrais, puis les echange un par un.</summary>
        void Poser(Copie c)
        {
            var aFaire = new List<Fichier>();
            try
            {
                foreach (var f in c.Fichiers)
                {
                    string v = Path.Combine(jeu, f.Nom); if (File.Exists(v) && Sha(v) == f.Sha) { File.Delete(v + Neuf); continue; }
                    aFaire.Add(f); Copier(Path.Combine(c.Dossier, f.Nom), v + Neuf, f);
                }
                foreach (var f in aFaire)
                {
                    Etape("swap " + f.Nom); string v = Path.Combine(jeu, f.Nom);
                    if (File.Exists(v)) { File.SetAttributes(v, FileAttributes.Normal); File.Replace(v + Neuf, v, null); File.SetLastWriteTimeUtc(v, f.Date); } else File.Move(v + Neuf, v);
                }
            }
            finally { foreach (var f in aFaire) try { File.Delete(Path.Combine(jeu, f.Nom) + Neuf); } catch { } }
        }

        /// <summary>Termine un retour interrompu (coupure de courant, lanceur ferme de force).</summary>
        public void Reprendre()
        {
            if (!File.Exists(Suivi) || EnCours()) return;
            var t = File.ReadAllLines(Suivi); var l = Liste();
            if (t.Length == 3 && t[2] == "end")   // sinon : coupe avant tout changement
            {
                var c = t.Take(2).Select(n => l.FirstOrDefault(x => x.Nom == n)).FirstOrDefault(x => x != null && Intacte(x));
                if (c != null) { Poser(c); Journal.Note("Interrupted return to a save copy completed: {0}", c.Nom); }
            }
            File.Delete(Suivi);
        }
    }
}
