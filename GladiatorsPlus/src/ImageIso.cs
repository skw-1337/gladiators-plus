// Gladiators Plus - monte une image .iso avec l'API de Windows (virtdisk.dll), comme l'Explorateur, sans droits d'administrateur.
using System;
using System.Runtime.InteropServices;

namespace GladiatorsPlus
{
    static class ImageIso
    {
        public const uint LectureSeule = 1, SansLettre = 2, Durable = 4;   // ATTACH_VIRTUAL_DISK_FLAG_*

        [StructLayout(LayoutKind.Sequential)] struct TypeStockage { public uint Appareil; public Guid Fournisseur; }
        [DllImport("virtdisk.dll", CharSet = CharSet.Unicode)] static extern int OpenVirtualDisk(ref TypeStockage type, string chemin, uint acces, uint options, IntPtr parametres, out IntPtr disque);
        [DllImport("virtdisk.dll")] static extern int AttachVirtualDisk(IntPtr disque, IntPtr securite, uint options, uint fournisseur, IntPtr parametres, IntPtr asynchrone);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        /// <summary>0 si l'image est montee, sinon le code d'erreur de Windows. Durable : elle le reste apres la fermeture du lanceur, jusqu'a ce qu'on l'ejecte.</summary>
        public static int Monter(string image, uint options = LectureSeule | Durable)
        {
            var t = new TypeStockage { Appareil = 1, Fournisseur = new Guid("EC984AEC-A0F9-47E9-901F-71415A66345B") };   // ISO, Microsoft
            IntPtr d; int err = OpenVirtualDisk(ref t, image, 0x000D0000, 0, IntPtr.Zero, out d);   // VIRTUAL_DISK_ACCESS_READ
            if (err != 0) return err;
            try { return AttachVirtualDisk(d, IntPtr.Zero, options, 0, IntPtr.Zero, IntPtr.Zero); }
            finally { CloseHandle(d); }
        }
    }
}
