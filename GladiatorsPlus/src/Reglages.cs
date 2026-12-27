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
            File.WriteAllLines(f, typeof(Reglages).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(c =>
            {
                object v = c.GetValue(this);
                return c.Name + " = " + (v is bool ? ((bool)v ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture));
            }).ToArray());
        }
    }
}
