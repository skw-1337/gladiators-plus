// Gladiators Plus - reglages du lanceur (fichier cle = valeur dans la reserve du jeu).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace GladiatorsPlus
{
    class Reglages
    {
        public string Mode = "solo";                // solo, reseau, internet, menu (fenetre de demarrage du jeu)
        public string Affichage = "bordure";        // bordure (sans bordure plein ecran), exclusif, fenetre
        public string Rendu = "max";                // resolution interne dgVoodoo : unforced (celle du jeu), 2x, 3x, max (ecran)
        public string Antialiasing = "4x";
        public int Anisotrope = 16;
        public int FpsMax = 60;
        public bool VSync = false;                 // inutile sans bordure (Windows compose deja l'image) et ajoute un retard
        public bool CurseurNet = true;              // retire le halo carre que le jeu dessine autour du curseur
        public bool CorrectifMemoire = true;        // plantage au hasard (tas du jeu)
        public bool CorrectifEcranNoir = true;      // attente de 15 s ou plus au lancement d'une partie
        public bool PasserIntro = false;
        public string ImagePerso = "";              // reglages d'image personnels, gardes quand un reglage tout pret est choisi : "rendu|antialiasing|anisotrope"
        public bool VerifierMaj = true;
        public string VersionApprise = "";          // "sha256=1.2.0" : version affichee par le jeu pour un exe non repertorie

        public static Reglages Charger(string f)
        {
            var r = new Reglages();
            if (!File.Exists(f)) return r;
            foreach (var l in File.ReadAllLines(f))
            {
                int i = l.IndexOf('='); if (i <= 0) continue;
                var c = typeof(Reglages).GetField(l.Substring(0, i).Trim(), BindingFlags.Public | BindingFlags.Instance);
                if (c == null) continue;
                string v = l.Substring(i + 1).Trim();
                int n;
                if (c.FieldType == typeof(int)) { if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) c.SetValue(r, n); }
                else if (c.FieldType == typeof(bool)) c.SetValue(r, v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                else c.SetValue(r, v);
            }
            return r;
        }

        public void Enregistrer(string f)
        {
            File.WriteAllLines(f, Lignes());
        }

        public string[] Lignes()
        {
            return typeof(Reglages).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(c =>
            {
                object v = c.GetValue(this);
                return c.Name + " = " + (v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture));
            }).ToArray();
        }

        // ------------------------------------------------------------------ reglages d'image tout prets

        static readonly string[][] Prets = { new[] { "leger", "unforced|off|1" }, new[] { "equilibre", "max|4x|16" }, new[] { "beau", "max|8x|16" } };
        string Image { get { return Rendu + "|" + Antialiasing + "|" + Anisotrope.ToString(CultureInfo.InvariantCulture); } }

        /// <summary>Reglage tout pret qui correspond, ou "perso". Le lire ne change rien ; l'ecrire est toujours un choix du joueur.</summary>
        public string Pret
        {
            get { var p = Prets.FirstOrDefault(x => x[1] == Image); return p == null ? "perso" : p[0]; }
            set
            {
                if (value == Pret) return;
                var p = Prets.FirstOrDefault(x => x[0] == value); string v = p == null ? ImagePerso : p[1]; var t = v.Split('|'); int n;
                if (t.Length != 3 || !int.TryParse(t[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return;   // aucun reglage personnel garde
                if (Pret == "perso") ImagePerso = Image;
                Rendu = t[0]; Antialiasing = t[1]; Anisotrope = n;
            }
        }
    }
}
