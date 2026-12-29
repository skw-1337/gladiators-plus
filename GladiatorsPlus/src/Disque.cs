// Gladiators Plus - installation depuis les CD ou leurs images, sans l'installateur d'origine.
// Le CD contient un Inno Setup 2.0 ou 3.0 : un exe (table des fichiers) et TheGladiators-N.bin (donnees, un par CD),
// ou un seul gros exe qui contient aussi les donnees (edition russe).
// On lit la table, on extrait les fichiers {app} et on verifie leur Adler-32. Rien n'est execute depuis le CD.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace GladiatorsPlus
{
    /// <summary>Contenu d'un CD : image .iso, image brute (.img, .bin) ou lecteur.</summary>
    class Disque : IDisposable
    {
        public readonly string Source;
        readonly FileStream image; readonly int taille = 2048, entete;     // secteur de l'image : 2048 octets, ou 2352 dont un en-tete
        readonly List<Fiche> fiches = new List<Fiche>();

        public class Fiche { public string Nom; public long Taille; public Func<Stream> Ouvrir; }

        public Disque(string source)
        {
            Source = source;
            if (Directory.Exists(source))
            {
                foreach (var f in new DirectoryInfo(source).GetFiles()) { var g = f; fiches.Add(new Fiche { Nom = g.Name, Taille = g.Length, Ouvrir = g.OpenRead }); }
                return;
            }
            image = new FileStream(Image(source), FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                var t = new byte[16]; Lire(image, t, 0, 16);
                if (t[0] == 0 && t[11] == 0 && t.Skip(1).Take(10).All(x => x == 255)) { taille = 2352; entete = t[15] == 2 ? 24 : 16; }
                var d = Secteur(16);
                if (Encoding.ASCII.GetString(d, 1, 5) != "CD001") throw new InvalidDataException("This file is not a CD image: " + Path.GetFileName(source));
                long lba = BitConverter.ToUInt32(d, 158); int total = BitConverter.ToInt32(d, 166);
                for (long s = 0; s * 2048 < total && s < 64; s++)
                {
                    var b = Secteur(lba + s);
                    for (int i = 0; i < 2048 && b[i] > 33 && i + b[i] <= 2048; i += b[i])
                    {
                        if ((b[i + 25] & 2) != 0) continue;     // dossier
                        long debut = BitConverter.ToUInt32(b, i + 2), n = BitConverter.ToUInt32(b, i + 10);
                        fiches.Add(new Fiche { Nom = Encoding.ASCII.GetString(b, i + 33, b[i + 32]).Split(';')[0], Taille = n, Ouvrir = () => new Flux(this, debut, n) });
                    }
                }
            }
            catch { image.Dispose(); throw; }
        }

        /// <summary>.ccd et .cue ne font que decrire l'image placee a cote.</summary>
        static string Image(string f)
        {
            string e = Path.GetExtension(f).ToLowerInvariant();
            if (e != ".ccd" && e != ".cue" && e != ".mds") return f;
            foreach (var x in new[] { ".img", ".bin", ".mdf", ".iso" }) if (File.Exists(Path.ChangeExtension(f, x))) return Path.ChangeExtension(f, x);
            throw new FileNotFoundException("The image that goes with " + Path.GetFileName(f) + " is missing.");
        }

        byte[] Secteur(long n) { var b = new byte[2048]; image.Position = n * taille + entete; Lire(image, b, 0, 2048); return b; }

        public static void Lire(Stream s, byte[] b, int p, int n)
        {
            while (n > 0) { int k = s.Read(b, p, n); if (k <= 0) throw new EndOfStreamException("The disc image is incomplete."); p += k; n -= k; }
        }

        /// <summary>Partie N des donnees, ou null si ce CD n'en a pas. Les numeros ne sont pas toujours dans les noms (THEGLA~1.BIN) : on compare la suite.</summary>
        public Fiche Donnees()
        {
            return fiches.Where(f => f.Nom.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) && f.Taille > 12).FirstOrDefault(f => { using (var s = f.Ouvrir()) { var t = new byte[8]; Lire(s, t, 0, 8); return Encoding.ASCII.GetString(t, 0, 7) == "idska32"; } });
        }

        public Fiche Programme()
        {
            return fiches.FirstOrDefault(f => f.Nom.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Table.Presente(f));
        }

        /// <summary>Le jeu reconnait son dernier CD a ce fichier.</summary>
        public bool Dernier { get { return fiches.Any(f => f.Nom.StartsWith("THEGLA", StringComparison.OrdinalIgnoreCase) && f.Nom.EndsWith(".zog", StringComparison.OrdinalIgnoreCase)); } }
        /// <summary>Image que Windows sait monter lui-meme, ou null (.img, .bin, .mdf... ou secteurs bruts).</summary>
        public string Montable { get { return image != null && taille == 2048 && image.Name.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ? image.Name : null; } }

        public void Dispose() { if (image != null) image.Dispose(); }

        /// <summary>Fichier dans une image : suite de secteurs.</summary>
        class Flux : Stream
        {
            readonly Disque d; readonly long debut, n; long p; long enCache = -1; byte[] cache; int nCache;
            public Flux(Disque d, long debut, long n) { this.d = d; this.debut = debut; this.n = n; }
            public override int Read(byte[] b, int o, int c)
            {
                if (p >= n || c <= 0) return 0;
                long bloc = p / (32 * 2048);
                if (bloc != enCache)
                {
                    long s0 = debut + bloc * 32; nCache = (int)Math.Min(32, (n - bloc * 65536 + 2047) / 2048);
                    var brut = new byte[nCache * d.taille]; cache = new byte[nCache * 2048];
                    d.image.Position = s0 * d.taille; Lire(d.image, brut, 0, brut.Length);
                    for (int i = 0; i < nCache; i++) Buffer.BlockCopy(brut, i * d.taille + d.entete, cache, i * 2048, 2048);
                    enCache = bloc;
                }
                int a = (int)(p % 65536), k = (int)Math.Min(Math.Min(c, nCache * 2048 - a), n - p);
                Buffer.BlockCopy(cache, a, b, o, k); p += k; return k;
            }
            public override long Position { get { return p; } set { p = value; } }
            public override long Seek(long o, SeekOrigin w) { return p = w == SeekOrigin.Begin ? o : w == SeekOrigin.Current ? p + o : n + o; }
            public override long Length { get { return n; } }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override void Flush() { }
            public override void SetLength(long v) { throw new NotSupportedException(); }
            public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        }
    }

    /// <summary>Table des fichiers d'un installateur Inno Setup 3.0.x.</summary>
    class Table
    {
        public class Entree { public string Nom; public int Premier, Dernier; public long Debut, Taille, Comprime; public uint Somme; public DateTime Date; public bool BZip; }
        public readonly List<Entree> Fichiers = new List<Entree>();
        static readonly byte[] Marque = Encoding.ASCII.GetBytes("Inno Setup Setup Data (");

        /// <summary>Place des donnees dans l'exe, ou 0 si elles sont dans des fichiers .bin.</summary>
        public readonly long Interne;
        /// <summary>Numero que l'installateur de cette edition enregistre lui-meme pour tous ses joueurs (edition russe), ou null.</summary>
        public readonly string Numero;

        /// <summary>Partie de l'exe qui contient la table : reperee par "Inno" + adresse en 0x30, puis par le tableau d'adresses.</summary>
        static byte[] Lire(Disque.Fiche f, out long interne)
        {
            interne = 0; if (f.Taille < 256) return null;
            using (var s = f.Ouvrir())
            {
                var t = new byte[12]; s.Position = 0x30; Disque.Lire(s, t, 0, 12);
                long a = BitConverter.ToUInt32(t, 4); if (Encoding.ASCII.GetString(t, 0, 4) != "Inno" || (uint)a != ~BitConverter.ToUInt32(t, 8) || a + 44 > f.Taille) return null;
                t = new byte[44]; s.Position = a; Disque.Lire(s, t, 0, 44);
                long d = BitConverter.ToUInt32(t, 36); interne = BitConverter.ToUInt32(t, 40);
                if (d >= a || a - d > 16 << 20) return null;
                var x = new byte[a - d]; s.Position = d; Disque.Lire(s, x, 0, x.Length);
                return x.Length > 64 && x.Take(Marque.Length).SequenceEqual(Marque) ? x : null;
            }
        }
        public static bool Presente(Disque.Fiche f) { long i; return Lire(f, out i) != null; }

        public Table(Disque.Fiche f)
        {
            long interne; var x = Lire(f, out interne); Interne = interne; int p = 0;
            if (x == null) throw new InvalidDataException("No installer was found on this disc.");
            string v = Encoding.ASCII.GetString(x, p, 64).TrimEnd('\0');
            if (!v.Contains("(3.0.") && !v.Contains("(2.0.")) throw new NotSupportedException("This disc uses an installer the launcher does not know yet (" + v + "). Install the game with the disc's own installer.");
            p += 64; byte[] a = Bloc(x, ref p), l = Bloc(x, ref p);
            const int R = 41; if (l.Length % R != 0) throw new InvalidDataException("Unexpected file table on this disc.");
            // entree : ..., destination, police, composants, taches, verification..., puis 40 octets fixes dont le rang des donnees a la fin
            var app = Encoding.ASCII.GetBytes("{app}\\");
            for (int i = 4; i < a.Length - 80; i++)
            {
                int j = 0; while (j < app.Length && a[i + j] == app[j]) j++; if (j < app.Length) continue;
                int n = BitConverter.ToInt32(a, i - 4); if (n < 7 || n > 200 || i + n > a.Length) continue;
                int q = i + n, rang = Rang(a, q); if (rang < 0 || rang >= l.Length / R) continue;
                int o = rang * R; byte drap = l[o + 40];
                var e = new Entree
                {
                    Nom = Encoding.Default.GetString(a, i + 6, n - 6), Premier = BitConverter.ToInt32(l, o), Dernier = BitConverter.ToInt32(l, o + 4), Debut = BitConverter.ToUInt32(l, o + 8),
                    Taille = BitConverter.ToUInt32(l, o + 12), Comprime = BitConverter.ToUInt32(l, o + 16), Somme = BitConverter.ToUInt32(l, o + 20), BZip = (drap & 4) != 0,
                };
                try { e.Date = DateTime.FromFileTime(BitConverter.ToInt64(l, o + 24)); } catch (ArgumentOutOfRangeException) { }
                if (e.Nom.Split('\\').Any(s => s == ".." || s == "" || s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException("Unsafe file name on this disc.");
                // les raccourcis, plus loin dans la table, citent aussi des fichiers {app} : le premier est le bon
                if (!Fichiers.Any(y => y.Nom.Equals(e.Nom, StringComparison.OrdinalIgnoreCase))) Fichiers.Add(e);
            }
            Numero = Suivant(a, "RegNumber", @"Software\Eugen Systems\The Gladiators");
            if (!Fichiers.Any(e => e.Nom.Equals(Jeu.NomExe, StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("The Gladiators was not found on this disc.");
        }

        /// <summary>Texte qui suit "cle" puis "nom" dans la table (entree de registre), ou null.</summary>
        static string Suivant(byte[] a, string nom, string cle)
        {
            Func<string, byte[]> t = s => BitConverter.GetBytes(s.Length).Concat(Encoding.ASCII.GetBytes(s)).ToArray(); var m = t(cle).Concat(t(nom)).ToArray();
            for (int i = 0; i + m.Length + 4 < a.Length; i++)
            {
                int j = 0; while (j < m.Length && a[i + j] == m[j]) j++; if (j < m.Length) continue;
                int n = BitConverter.ToInt32(a, i + j); if (n > 0 && n < 100 && i + j + 4 + n <= a.Length) return Encoding.ASCII.GetString(a, i + j + 4, n);
            }
            return null;
        }

        /// <summary>Rang des donnees apres la destination : 3 ou 4 textes selon la version (vides en general), versions de Windows (00 00 00 04 00 00 00 04 ...), puis le rang.</summary>
        static int Rang(byte[] a, int q)
        {
            for (int t = 0; t < 3; t++) { if (q + 4 > a.Length) return -1; int n = BitConverter.ToInt32(a, q); if (n < 0 || n > 200) return -1; q += 4 + n; }
            for (int d = 0; d < 12; d++)
                if (q + d + 24 <= a.Length && a[q + d] == 4 && a[q + d + 4] == 4) return BitConverter.ToInt32(a, q + d + DecalageRang);
            return -1;
        }
        const int DecalageRang = 17;

        static byte[] Bloc(byte[] x, ref int p)
        {
            uint crc = BitConverter.ToUInt32(x, p); if (Crc32.De(x, p + 4, 8) != crc) throw new InvalidDataException("The disc's file table is damaged.");
            int c = BitConverter.ToInt32(x, p + 4), u = BitConverter.ToInt32(x, p + 8), n = c == -1 ? u : c; p += 12;
            var m = new MemoryStream();
            while (n > 0)
            {
                int k = Math.Min(4096, n); if (Crc32.De(x, p + 4, k) != BitConverter.ToUInt32(x, p)) throw new InvalidDataException("The disc's file table is damaged.");
                m.Write(x, p + 4, k); p += 4 + k; n -= k;
            }
            if (c == -1) return m.ToArray();
            m.Position = 2; var r = new byte[u]; using (var z = new DeflateStream(m, CompressionMode.Decompress)) Disque.Lire(z, r, 0, u);
            return r;
        }

        /// <summary>Extrait les fichiers du jeu dans un dossier vide. parties : donnees du CD 1, du CD 2...</summary>
        public void Extraire(Disque.Fiche[] parties, string cible, Action<int> avance)
        {
            var l = Fichiers.Where(e => !e.Nom.StartsWith("unins", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (l.Any(e => e.BZip)) throw new NotSupportedException("This disc is compressed in a way the launcher does not know yet. Install the game with the disc's own installer.");
            long total = Math.Max(1, l.Sum(e => e.Taille)), fait = 0;
            foreach (var e in l)
            {
                string f = Path.Combine(cible, e.Nom); Directory.CreateDirectory(Path.GetDirectoryName(f));
                using (var w = File.Create(f)) Copier(e, parties, w, n => { fait += n; avance((int)(fait * 100 / total)); });
                if (e.Date.Year > 1990) File.SetLastWriteTime(f, e.Date);
            }
        }

        /// <summary>Decompresse un fichier du CD vers un flux et verifie sa somme.</summary>
        public void Copier(Entree e, Disque.Fiche[] parties, Stream w, Action<int> ajoute = null)
        {
            if (e.BZip) throw new NotSupportedException("This disc is compressed in a way the launcher does not know yet.");
            if (e.Dernier > parties.Length) throw new InvalidOperationException("Disc " + e.Dernier + " is missing.");
            using (var s = new Suite(parties, e.Premier - 1, Interne + e.Debut))
            {
                var h = new byte[6]; Disque.Lire(s, h, 0, 6);
                if (h[0] != 'z' || h[1] != 'l' || h[2] != 'b' || h[3] != 0x1a) throw new InvalidDataException("The discs do not match each other, or the image is damaged.");
                uint somme = 1; long reste = e.Taille; var t = new byte[1 << 18];
                using (var z = new DeflateStream(s, CompressionMode.Decompress))
                    while (reste > 0) { int n = (int)Math.Min(t.Length, reste); Disque.Lire(z, t, 0, n); w.Write(t, 0, n); somme = Adler32(somme, t, n); reste -= n; if (ajoute != null) ajoute(n); }
                if (somme != e.Somme) throw new InvalidDataException(e.Nom + " does not match its checksum: the disc image is damaged.");
            }
        }

        public static uint Adler32(uint a, byte[] t, int n)
        {
            uint x = a & 0xFFFF, y = a >> 16;
            for (int i = 0; i < n; ) { for (int f = Math.Min(n, i + 5552); i < f; i++) { x += t[i]; y += x; } x %= 65521; y %= 65521; }
            return y << 16 | x;
        }

        /// <summary>Les donnees passent d'un CD au suivant ; chaque partie commence par un en-tete de 12 octets.</summary>
        class Suite : Stream
        {
            readonly Disque.Fiche[] l; int i; Stream s;
            public Suite(Disque.Fiche[] l, int i, long debut) { this.l = l; this.i = i; s = l[i].Ouvrir(); s.Position = debut; }
            public override int Read(byte[] b, int o, int c)
            {
                int n = s.Read(b, o, c);
                while (n == 0 && c > 0 && i + 1 < l.Length) { s.Dispose(); s = l[++i].Ouvrir(); s.Position = 12; n = s.Read(b, o, c); }
                return n;
            }
            protected override void Dispose(bool d) { if (d) s.Dispose(); base.Dispose(d); }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin w) { throw new NotSupportedException(); }
            public override void SetLength(long v) { throw new NotSupportedException(); }
            public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
        }
    }

    static class Crc32
    {
        static readonly uint[] t = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; return c; }).ToArray();
        public static uint Suite(uint crc, byte[] b, int p, int n) { uint c = ~crc; for (int i = p; i < p + n; i++) c = t[(c ^ b[i]) & 255] ^ (c >> 8); return ~c; }
        public static uint De(byte[] b, int p, int n) { return Suite(0, b, p, n); }
    }
}
