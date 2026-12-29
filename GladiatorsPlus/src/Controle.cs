// Gladiators Plus - page "tout verifier" : un voyant par point, et de quoi reparer ce qui peut l'etre sans risque.
using System;
using System.Collections.Generic;
using System.IO;

namespace GladiatorsPlus
{
    /// <summary>Un point verifie. Reparer vaut null si le lanceur ne peut rien y faire lui-meme.</summary>
    class Constat { public string Nom, Texte; public bool Bon; public Action<Action<string>> Reparer; }

    static class Controle
    {
        public const string Disque = "GAME DISC";

        /// <summary>disque : vrai si le dernier CD est dans un lecteur ; numero : vrai si un numero est enregistre. Le numero n'est jamais lu ici.</summary>
        public static List<Constat> Examiner(Jeu j, EtatVersion v, bool directPlay, bool disque, bool numero)
        {
            var l = new List<Constat>(); Action<string, bool, string, Action<Action<string>>> p = (n, bon, t, r) => l.Add(new Constat { Nom = n, Bon = bon, Texte = t, Reparer = bon || !j.Inscriptible ? null : r });
            bool la = File.Exists(j.Exe); string image = Cd.ImageRetenue(j.Reserve);
            p("GAME", la, la ? "Found." : "The Gladiators.exe is not here. Choose its folder in FILES AND LOG.", null);
            if (v.Action == Action12.Reparer) p("VERSION", false, "A file left over from 1.2 makes this version crash. REPAIR moves it aside.", s => j.Reparer());
            else if (v.Titre.EndsWith("did not start")) p("VERSION", false, v.Titre + ". See the first page.", null);
            else if (v.Titre.EndsWith("(patch data missing)")) p("VERSION", false, "DataZPatch001.dat is missing. Install the 1.1 patch again.", null);
            else p("VERSION", v.Titre != "Version not readable", v.Titre + ".", null);
            p("WRITE ACCESS", j.Inscriptible, j.Inscriptible ? "The game can save here." : "Windows blocks saving here. Use COPY THE GAME on the first page.", null);
            p(Disque, disque || image != null, disque ? "The last CD is in a drive." : image != null ? "Its image will be mounted when you play." : "The last CD is in no drive. REPAIR lets you choose its image.", s => { });
            string d = j.EtatD3drm(); p("D3DRM.DLL", d == null, d ?? "In place.", File.Exists(Jeu.D3drmFournie) ? (Action<Action<string>>)(s => j.InstallerD3drm()) : null);
            bool dg = j.DgVoodooPresent; p("DGVOODOO", dg, dg ? "In place." : "Not here yet. REPAIR downloads it from its author's page.", s => j.InstallerDgVoodoo(s));
            p("DIRECTPLAY", directPlay, directPlay ? "On." : "Off. Open \"Turn Windows features on or off\", then Legacy Components.", null);
            p("SERIAL NUMBER", numero, numero ? "One is saved for this game. Only the game can check it." : "None is saved. INSTALL FROM CD asks for the one on your box.", null);
            return l;
        }
    }
}
