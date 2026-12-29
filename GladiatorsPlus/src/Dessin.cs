// Gladiators Plus - dessin : plaques de metal aux coins coupes, traits cyan et casque de gladiateur, dans l'esprit des
// menus du jeu. Tout est trace ici (aucune image du jeu).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

namespace GladiatorsPlus
{
    static class Dessin
    {
        public static readonly Color Cyan = Color.FromArgb(0, 232, 244), Noir = Color.FromArgb(5, 6, 8), Clair = Color.FromArgb(232, 234, 238),
            Gris = Color.FromArgb(150, 154, 162), Ombre = Color.FromArgb(84, 88, 96), Or = Color.FromArgb(255, 196, 64);

        static FontFamily Famille(string nom) { try { return new FontFamily(nom); } catch (ArgumentException) { return FontFamily.GenericSansSerif; } }
        static readonly FontFamily Titres = Famille("Impact"), Textes = Famille("Segoe UI");
        // tailles en pixels logiques : la fenetre applique une seule echelle a tout le dessin
        public static Font Gros(float t) { return new Font(Titres, t, FontStyle.Regular, GraphicsUnit.Pixel); }
        public static Font Texte(float t) { return new Font(Textes, t, FontStyle.Regular, GraphicsUnit.Pixel); }

        public static PointF[] P(params float[] v) { return Enumerable.Range(0, v.Length / 2).Select(i => new PointF(v[2 * i], v[2 * i + 1])).ToArray(); }

        /// <summary>Pour les tests : appele avec chaque texte qui ne tient pas dans sa place.</summary>
        public static Action<string> TexteCoupe = null;

        public static void Ecrire(Graphics g, string t, Font f, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Near, bool ajuste = false)
        {
            if (ajuste)   // une ligne : retrecit jusqu'a tenir dans la largeur
                for (float t2 = f.Size; t2 > 10 && g.MeasureString(t, f).Width > r.Width; ) { t2 -= 1; f = new Font(f.FontFamily, t2, f.Style, GraphicsUnit.Pixel); }
            using (var b = new SolidBrush(c)) using (var s = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisWord })
            {
                if (TexteCoupe != null) { int n, l; g.MeasureString(t, f, r.Size, s, out n, out l); if (n < t.TrimEnd().Length || g.MeasureString(t, f, new SizeF(r.Width, 5000), s).Height > r.Height + 4) TexteCoupe(t); }
                g.DrawString(t, f, b, r, s);
            }
        }

        /// <summary>Zone de texte dans une image : Windows ne la dessine pas tant que la fenetre est cachee.</summary>
        public static void Champ(Graphics g, System.Windows.Forms.TextBox t)
        {
            using (var b = new SolidBrush(t.BackColor)) g.FillRectangle(b, t.Bounds);
            System.Windows.Forms.TextRenderer.DrawText(g, t.Text, t.Font, Rectangle.Inflate(t.Bounds, -3, -2), t.ForeColor, System.Windows.Forms.TextFormatFlags.NoPrefix | System.Windows.Forms.TextFormatFlags.Left);
        }

        /// <summary>Plaque aux coins haut-gauche et bas-droit coupes.</summary>
        public static PointF[] Plaque(RectangleF r, float c)
        {
            return P(r.X + c, r.Y, r.Right, r.Y, r.Right, r.Bottom - c, r.Right - c, r.Bottom, r.X, r.Bottom, r.X, r.Y + c);
        }

        public static void Metal(Graphics g, RectangleF r, float coupe, bool vif, bool inactif)
        {
            var o = Plaque(new RectangleF(r.X + 5, r.Y + 6, r.Width, r.Height), coupe);
            using (var b = new SolidBrush(Color.FromArgb(60, 63, 70))) g.FillPolygon(b, o);
            var p = Plaque(r, coupe);
            Color a = inactif ? Color.FromArgb(92, 95, 102) : Color.FromArgb(238, 239, 242), z = inactif ? Color.FromArgb(66, 69, 75) : Color.FromArgb(158, 162, 170);
            using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), a, z, 90f)) g.FillPolygon(b, p);
            if (vif)
            {
                for (int i = 3; i > 0; i--) using (var q = new Pen(Color.FromArgb(70, Cyan), 3 + i * 4) { LineJoin = LineJoin.Miter }) g.DrawPolygon(q, p);
                using (var q = new Pen(Cyan, 3)) g.DrawPolygon(q, p);
            }
            else using (var q = new Pen(Noir, 2)) g.DrawPolygon(q, p);
        }

        public static void Fond(Graphics g, int w, int h)
        {
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(4, 5, 7), Color.FromArgb(20, 23, 28), 25f)) g.FillRectangle(b, 0, 0, w, h);
            using (var p = new Pen(Color.FromArgb(34, 38, 45), 2))
            {
                foreach (int d in new[] { 300, 380, 520 }) g.DrawEllipse(p, 470 - d / 2, 330 - d / 2, d, d);
                g.DrawLines(p, P(470, 70, 560, 70, 600, 110, 600, 200)); g.DrawLines(p, P(0, 210, 90, 210, 130, 250, 300, 250));
                g.DrawLines(p, P(330, h, 330, 540, 380, 490, 560, 490)); g.DrawLines(p, P(560, 330, 640, 330)); g.DrawLines(p, P(470, 40, 470, 610));
            }
            using (var b = new SolidBrush(Color.FromArgb(34, 38, 45))) for (int i = 0; i < 9; i++) g.FillRectangle(b, 520 + i % 3 * 26, 84 + i / 3 * 9, 20 - i % 2 * 7, 4);
        }

        public static void Logo(Graphics g, float x, float y)
        {
            using (var ch = new GraphicsPath()) using (var f = new StringFormat(StringFormat.GenericTypographic))
            {
                ch.AddString("GLADIATORS", Titres, 0, 92, new PointF(x, y), f);
                var r = ch.GetBounds();
                using (var p = new Pen(Color.FromArgb(70, 74, 82), 7) { LineJoin = LineJoin.Miter, MiterLimit = 2 }) g.DrawPath(p, ch);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), Color.White, Color.FromArgb(128, 132, 142), 90f)) g.FillPath(b, ch);
                float bas = r.Bottom + 10;
                using (var b = new SolidBrush(Color.FromArgb(190, 194, 202))) g.FillRectangle(b, r.X, bas, r.Width, 17);
                using (var t = Gros(13)) for (int i = 0; i < 20; i++) Ecrire(g, "GALACTIC CIRCUS GAMES".Substring(i, 1), t, Noir, new RectangleF(r.X + 8 + i * (r.Width - 24) / 20, bas - 1, 24, 20));
                using (var t = Gros(13)) Ecrire(g, "S", t, Noir, new RectangleF(r.X + 8 + 20 * (r.Width - 24) / 20, bas - 1, 24, 20));
                // le "plus"
                float cx = r.Right + 34, cy = r.Y + r.Height / 2;
                var plus = P(cx - 9, cy - 28, cx + 9, cy - 28, cx + 9, cy - 9, cx + 28, cy - 9, cx + 28, cy + 9, cx + 9, cy + 9, cx + 9, cy + 28, cx - 9, cy + 28, cx - 9, cy + 9, cx - 28, cy + 9, cx - 28, cy - 9, cx - 9, cy - 9);
                using (var p = new Pen(Color.FromArgb(60, Cyan), 12)) g.DrawPolygon(p, plus);
                using (var b = new SolidBrush(Cyan)) g.FillPolygon(b, plus);
            }
        }

        /// <summary>Casque de gladiateur en aplats, contre-jour cyan. Dessine dans un repere de 300 x 380.</summary>
        public static void Casque(Graphics g, float x, float y, float k)
        {
            var etat = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(k, k);
            var crete = P(150, 0, 196, 6, 236, 34, 262, 80, 270, 140, 244, 120, 226, 84, 196, 58, 150, 50, 104, 58, 74, 84, 56, 120, 30, 140, 38, 80, 64, 34, 104, 6);
            var masque = P(150, 44, 200, 54, 236, 90, 250, 150, 262, 176, 300, 200, 262, 206, 254, 268, 226, 326, 184, 372, 164, 350, 164, 250, 136, 250, 136, 350, 116, 372, 74, 326, 46, 268, 38, 206, 0, 200, 38, 176, 50, 150, 64, 90, 100, 54);
            foreach (var f in new[] { crete, masque })
                for (int i = 4; i > 0; i--) using (var p = new Pen(Color.FromArgb(40, Cyan), i * 9) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, f);
            foreach (var f in new[] { crete, masque }) using (var p = new Pen(Cyan, 7) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, f);
            Action<Color, float[]> a = (c, v) => { using (var b = new SolidBrush(c)) g.FillPolygon(b, P(v)); };
            using (var b = new SolidBrush(Color.FromArgb(22, 62, 72))) g.FillPolygon(b, crete);
            for (int i = -4; i <= 4; i++) a(Color.FromArgb(10, 28, 34), new float[] { 150 + i * 24 - 3, 2 + i * i * 3.4f, 150 + i * 24 + 3, 2 + i * i * 3.4f, 150 + i * 19 + 1, 54 + i * i * 2.6f, 150 + i * 19 - 1, 54 + i * i * 2.6f });
            using (var b = new SolidBrush(Color.FromArgb(104, 109, 119))) g.FillPolygon(b, masque);
            a(Color.FromArgb(58, 62, 70), new float[] { 150, 44, 100, 54, 64, 90, 50, 150, 38, 176, 0, 200, 38, 206, 46, 268, 74, 326, 116, 372, 136, 350, 136, 250, 150, 250 });
            a(Color.FromArgb(200, 204, 212), new float[] { 200, 54, 236, 90, 250, 150, 258, 172, 232, 160, 218, 104, 184, 66 });
            a(Color.FromArgb(168, 173, 182), new float[] { 262, 206, 254, 268, 226, 326, 190, 366, 206, 316, 232, 264, 240, 212 });
            a(Color.FromArgb(150, 155, 165), new float[] { 143, 40, 157, 40, 162, 150, 158, 240, 142, 240, 138, 150 });      // arete
            a(Color.FromArgb(222, 225, 231), new float[] { 150, 40, 157, 40, 162, 150, 158, 240, 150, 240 });
            a(Color.FromArgb(132, 137, 147), new float[] { 40, 146, 128, 160, 138, 172, 40, 170 });                           // arcades
            a(Color.FromArgb(214, 218, 225), new float[] { 260, 146, 172, 160, 162, 172, 260, 170 });
            a(Noir, new float[] { 52, 174, 134, 178, 134, 206, 112, 218, 64, 206 }); a(Noir, new float[] { 248, 174, 166, 178, 166, 206, 188, 218, 236, 206 });
            foreach (int s in new[] { -1, 1 })
            {
                var oeil = P(150 + s * 30, 194, 150 + s * 76, 184, 150 + s * 70, 200, 150 + s * 42, 206);
                using (var p = new Pen(Color.FromArgb(90, Cyan), 9)) g.DrawPolygon(p, oeil);
                using (var b = new SolidBrush(Color.FromArgb(214, 254, 255))) g.FillPolygon(b, oeil);
                for (int i = 0; i < 3; i++) a(Noir, new float[] { 150 + s * (34 + i * 20), 270 - i * 8, 150 + s * (40 + i * 20), 268 - i * 8, 150 + s * (38 + i * 16), 326 - i * 14, 150 + s * (33 + i * 16), 328 - i * 14 });
            }
            g.Restore(etat);
        }
    }
}
