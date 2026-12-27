/* Gladiators Plus - remplacant minimal de d3drm.dll (Direct3D Retained Mode, retire de Windows depuis Vista).
   The Gladiators charge cette DLL dynamiquement et n'appelle que deux fonctions mathematiques.
   Ecrit d'apres la documentation publique de Direct3DRM ; aucun code de Microsoft. Sans CRT.

   Au chargement, la DLL regle aussi, en memoire, le tas du jeu (ReglerTas) et sa lecture des titres (ReglerTitres) : l'exe sur le disque n'est jamais modifie. */
#include <windows.h>

typedef struct { float x, y, z; } V;
int _fltused = 0;
static double rac(double v) { __asm { fld v
 fsqrt
 fstp v } return v; }
static double sinus(double v) { __asm { fld v
 fsin
 fstp v } return v; }
static double cosinus(double v) { __asm { fld v
 fcos
 fstp v } return v; }

/* norme le vecteur sur place ; le vecteur nul devient (1,0,0) */
V *__stdcall D3DRMVectorNormalize(V *v)
{
    double n = rac((double)v->x * v->x + (double)v->y * v->y + (double)v->z * v->z);
    if (n != 0.0) { v->x = (float)(v->x / n); v->y = (float)(v->y / n); v->z = (float)(v->z / n); }
    else { v->x = 1.0f; v->y = 0.0f; v->z = 0.0f; }
    return v;
}

/* rotation de v autour de axe (formule de Rodrigues), resultat norme */
V *__stdcall D3DRMVectorRotate(V *r, V *v, V *axe, float theta)
{
    V a, p; double c = cosinus(theta), s = sinus(theta), d;
    a = *D3DRMVectorNormalize(axe);   /* l'original norme aussi l'axe de l'appelant */
    p = *v;
    d = ((double)a.x * p.x + (double)a.y * p.y + (double)a.z * p.z) * (1.0 - c);
    r->x = (float)(p.x * c + ((double)a.y * p.z - (double)a.z * p.y) * s + a.x * d);
    r->y = (float)(p.y * c + ((double)a.z * p.x - (double)a.x * p.z) * s + a.y * d);
    r->z = (float)(p.z * c + ((double)a.x * p.y - (double)a.y * p.x) * s + a.z * d);
    return D3DRMVectorNormalize(r);
}


/* Tas du jeu : dlmalloc 2.6 du runtime Borland. free() rend a Windows le haut du tas des qu'il depasse 256 Ko
   (malloc_trim) ; quand les zones du tas ne sont pas contigues, le sbrk emule libere (VirtualFree) une zone qui
   contient encore des objets vivants, et le jeu plante au hasard (environ un lancement sur six sous Windows 11).
   On met le seuil trim_threshold (etat + 0x344) au maximum, comme mallopt(M_TRIM_THRESHOLD) : le tas n'est plus
   jamais rendu avant la fin du jeu. L'adresse de l'etat est lue dans free(), repere par signature (une seule
   occurrence exigee), donc sans dependre de la version de l'exe. Rien n'est ecrit au moindre doute. */
static const BYTE SIG[] = { 0x55,0x8B,0xEC,0x83,0xC4,0xEC,0x53,0x56,0x57,0x8B,0x45,0x08,0xBE };  /* free : ..., mov esi, etat */
static const BYTE SUITE[] = { 0x85,0xC0,0x0F,0x84 };                                             /* test eax,eax ; je fin */

static int Pareil(const BYTE *a, const BYTE *b, int n) { while (n--) if (*a++ != *b++) return 0; return 1; }

static int Lisible(const void *p, DWORD n, DWORD droits)
{
    MEMORY_BASIC_INFORMATION i;
    return VirtualQuery(p, &i, sizeof i) && i.State == MEM_COMMIT && (i.Protect & droits) && !(i.Protect & PAGE_GUARD)
        && (DWORD)p + n <= (DWORD)i.BaseAddress + i.RegionSize;
}

/* 1 = regle, 2 = tas pas encore initialise, 0 = non reconnu */
static int ReglerTas(void)
{
    BYTE *base = (BYTE *)GetModuleHandleA(0), *p, *fin, *trouve = 0;
    IMAGE_NT_HEADERS *nt = (IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew);
    BYTE *bout = base + nt->OptionalHeader.SizeOfImage;
    MEMORY_BASIC_INFORMATION i;
    DWORD *etat;
    for (p = base; p < bout && VirtualQuery(p, &i, sizeof i); p = (BYTE *)i.BaseAddress + i.RegionSize)
    {
        if (i.State != MEM_COMMIT || !(i.Protect & 0xEE) || (i.Protect & PAGE_GUARD)) continue;
        fin = (BYTE *)i.BaseAddress + i.RegionSize - sizeof SIG - 4 - sizeof SUITE;
        for (; p < fin; p++)
            if (*p == 0x55 && Pareil(p, SIG, sizeof SIG) && Pareil(p + sizeof SIG + 4, SUITE, sizeof SUITE))
            { if (trouve) return 0; trouve = p; }
    }
    if (!trouve) return 0;
    etat = *(DWORD **)(trouve + sizeof SIG);
    if ((BYTE *)etat < base || (BYTE *)etat >= bout || !Lisible(etat, 0x360, 0xCC)) return 0;
    if (!etat[0]) return 2;
    if (etat[0x344 / 4] != 0x40000 || etat[0x34C / 4] != 0x40000) return 0;   /* valeurs d'usine attendues */
    etat[0x344 / 4] = 0x7FFFFFFF;
    return 1;
}

/* Titres des fenetres. Au lancement d'une partie, le jeu demande leur titre (GetWindowTextA) a toutes les fenetres
   du systeme. Pour une fenetre du meme processus, Windows envoie alors WM_GETTEXT et attend la reponse ; or DXGI y
   cree une fenetre interne (DXGIWatchdogThreadWindow) dont le thread ne traite pas ses messages : ecran noir de 15 s
   ou plus, des que le jeu a le focus. Pour les fenetres d'un autre thread du jeu, on lit donc le titre que Windows
   garde en memoire, sans attendre. La reponse est la meme : le jeu voit toujours toutes les fenetres et leurs titres. */
typedef int (WINAPI *TitreA)(HWND, LPSTR, int);
typedef int (WINAPI *TitreW)(HWND, LPWSTR, int);
typedef DWORD (WINAPI *FilDe)(HWND, LPDWORD);
static TitreA titreA; static TitreW titreInterne; static FilDe filDe;

static int WINAPI TitreSansAttente(HWND f, LPSTR s, int n)
{
    DWORD pid = 0, fil = filDe(f, &pid); WCHAR w[256]; int k;
    if (!fil || pid != GetCurrentProcessId() || fil == GetCurrentThreadId() || !s || n <= 0) return titreA(f, s, n);
    w[0] = 0; titreInterne(f, w, 256); w[255] = 0;
    for (k = 0; w[k]; k++) ;
    k = k ? WideCharToMultiByte(CP_ACP, 0, w, k, s, n - 1, 0, 0) : 0;
    s[k] = 0;
    return k;
}

/* remplace l'adresse de GetWindowTextA dans les imports du jeu, en memoire ; renvoie le nombre d'imports (0 a 9) */
static int RemplacerImport(void *de, void *par);

static int ReglerTitres(void)
{
    HMODULE u = GetModuleHandleA("user32.dll");
    if (!u) return 0;
    titreA = (TitreA)GetProcAddress(u, "GetWindowTextA");
    titreInterne = (TitreW)GetProcAddress(u, "InternalGetWindowText");
    filDe = (FilDe)GetProcAddress(u, "GetWindowThreadProcessId");
    if (!titreA || !titreInterne || !filDe) return 0;
    return RemplacerImport((void *)titreA, (void *)TitreSansAttente);
}

/* Affichage. On suit Direct3DCreate8 -> CreateDevice -> Present et SetCursorProperties (tables de methodes, en memoire).
   GLADIATORSPLUS (variable d'environnement posee par le lanceur) choisit : 'P' = plein ecran sans bordure, 'C' = curseur net.
   - Plein ecran : le jeu impose 1024x768 a sa fenetre apres la creation du peripherique. On lui redonne la taille de
     l'ecran a chaque Present ou elle ne l'a plus : des la premiere image, dans le fil du jeu, jamais pendant l'initialisation.
   - Curseur : le jeu dessine un halo anime autour de la fleche dans une image de 32x32 ; il est coupe net et forme un
     carre. On ne garde que les pixels opaques et leur bord immediat. La surface du jeu est remise telle quelle apres. */
typedef HRESULT (WINAPI *M2)(void *, void *);
typedef HRESULT (WINAPI *M1)(void *);
typedef HRESULT (WINAPI *M4)(void *, DWORD, DWORD, void *);
typedef HRESULT (WINAPI *M5)(void *, DWORD, DWORD, DWORD, DWORD);
typedef HRESULT (WINAPI *Creer)(void *, DWORD, DWORD, HWND, DWORD, DWORD *, void ***);
typedef void **(WINAPI *Create8)(UINT);
typedef struct { int pas; BYTE *bits; } Verrou;
static Create8 create8; static Creer creer; static M5 present; static M4 curseur;
static HWND fenetre; static int plein, net;
static BOOL (WINAPI *getRect)(HWND, RECT *);
static BOOL (WINAPI *setPos)(HWND, HWND, int, int, int, int, UINT);
static LONG (WINAPI *getStyle)(HWND, int);
static LONG (WINAPI *setStyle)(HWND, int, LONG);
static HMONITOR (WINAPI *moniteur)(HWND, DWORD);
static BOOL (WINAPI *infoMoniteur)(HMONITOR, MONITORINFO *);
static BOOL (WINAPI *reduite)(HWND);

static void *Remplacer(void **table, int i, void *par)
{
    void *a = table[i]; DWORD avant;
    if (a == par || !VirtualProtect(table + i, 4, PAGE_EXECUTE_READWRITE, &avant)) return 0;
    table[i] = par; VirtualProtect(table + i, 4, avant, &avant);
    return a;
}

static HRESULT WINAPI Present8(void *d, DWORD a, DWORD b, DWORD c, DWORD e)
{
    if (plein && fenetre && !reduite(fenetre))
    {
        RECT r, *m; MONITORINFO i; LONG s = getStyle(fenetre, GWL_STYLE);
        i.cbSize = sizeof i; m = &i.rcMonitor;
        if (getRect(fenetre, &r) && infoMoniteur(moniteur(fenetre, 2), &i) &&
            ((s & 0xC40000) || r.left != m->left || r.top != m->top || r.right != m->right || r.bottom != m->bottom))
        {
            setStyle(fenetre, GWL_STYLE, (s & ~0xCF0000) | WS_POPUP);
            setPos(fenetre, 0, m->left, m->top, m->right - m->left, m->bottom - m->top, SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }
    }
    return present(d, a, b, c, e);
}

static HRESULT WINAPI Curseur8(void *d, DWORD hx, DWORD hy, void *surface)
{
    static DWORD copie[32 * 32]; void **t = surface ? *(void ***)surface : 0;
    DWORD q[8]; Verrou v; int x, y, i, j, opaques = 0; HRESULT r;
    if (!net || !t || ((M2)t[8])(surface, q) < 0 || q[0] != 21 || q[6] != 32 || q[7] != 32 || ((M4)t[9])(surface, (DWORD)&v, 0, 0) < 0)
        return curseur(d, hx, hy, surface);
#define PIX(X, Y) (((DWORD *)(v.bits + (Y) * v.pas))[X])
    for (y = 0; y < 32; y++) for (x = 0; x < 32; x++) { copie[y * 32 + x] = PIX(x, y); if (PIX(x, y) >> 24 >= 250) opaques++; }
    if (opaques >= 24)   /* un curseur entierement translucide est laisse tel quel */
        for (y = 0; y < 32; y++) for (x = 0; x < 32; x++)
        {
            int garde = 0;
            for (j = y - 1; j <= y + 1; j++) for (i = x - 1; i <= x + 1; i++)
                if (i >= 0 && j >= 0 && i < 32 && j < 32 && copie[j * 32 + i] >> 24 >= 250) garde = 1;
            if (!garde) PIX(x, y) = 0;
        }
    ((M1)t[10])(surface);
    r = curseur(d, hx, hy, surface);
    if (((M4)t[9])(surface, (DWORD)&v, 0, 0) >= 0)
    {
        for (y = 0; y < 32; y++) for (x = 0; x < 32; x++) PIX(x, y) = copie[y * 32 + x];
        ((M1)t[10])(surface);
    }
    return r;
}

static HRESULT WINAPI Creer8(void *s, DWORD a, DWORD type, HWND f, DWORD o, DWORD *pp, void ***dev)
{
    HRESULT r = creer(s, a, type, f, o, pp, dev);
    if (r >= 0 && dev && *dev)
    {
        void **t = (void **)**dev, *x;
        fenetre = pp && pp[6] ? (HWND)pp[6] : f;   /* hDeviceWindow */
        if ((x = Remplacer(t, 15, Present8))) present = (M5)x;
        if ((x = Remplacer(t, 10, Curseur8))) curseur = (M4)x;
    }
    return r;
}

static void **WINAPI Direct3D8(UINT v)
{
    void **o = create8(v), *x;
    if (o && (x = Remplacer((void **)*o, 15, Creer8))) creer = (Creer)x;
    return o;
}

/* remplace une adresse importee partout dans l'image du jeu ; nombre d'imports trouves (0 a 9) */
static int RemplacerImport(void *de, void *par)
{
    BYTE *base = (BYTE *)GetModuleHandleA(0), *p, *fin;
    BYTE *bout = base + ((IMAGE_NT_HEADERS *)(base + ((IMAGE_DOS_HEADER *)base)->e_lfanew))->OptionalHeader.SizeOfImage;
    MEMORY_BASIC_INFORMATION i; DWORD avant; int n = 0;
    for (p = base; p < bout && VirtualQuery(p, &i, sizeof i); p = (BYTE *)i.BaseAddress + i.RegionSize)
    {
        if (i.State != MEM_COMMIT || !(i.Protect & 0xEE) || (i.Protect & PAGE_GUARD)) continue;
        fin = (BYTE *)i.BaseAddress + i.RegionSize;
        for (; p + 4 <= fin; p += 4)
            if (*(void **)p == de && VirtualProtect(p, 4, PAGE_EXECUTE_READWRITE, &avant))
            { *(void **)p = par; VirtualProtect(p, 4, avant, &avant); n++; }
    }
    return n > 9 ? 9 : n;
}

/* une option du lanceur est-elle presente dans GLADIATORSPLUS ? (jeu lance sans le lanceur : aucune) */
static int Option(char o)
{
    char v[16]; DWORD k, n = GetEnvironmentVariableA("GLADIATORSPLUS", v, sizeof v);
    for (k = 0; n < sizeof v && k < n; k++) if (v[k] == o) return 1;
    return 0;
}

static int ReglerAffichage(void)
{
    HMODULE d = GetModuleHandleA("d3d8.dll"), u = GetModuleHandleA("user32.dll");
    plein = Option('P'); net = Option('C');
    if (!d || !u || !(plein || net)) return 0;
    *(FARPROC *)&getRect = GetProcAddress(u, "GetWindowRect"); *(FARPROC *)&setPos = GetProcAddress(u, "SetWindowPos");
    *(FARPROC *)&getStyle = GetProcAddress(u, "GetWindowLongA"); *(FARPROC *)&setStyle = GetProcAddress(u, "SetWindowLongA");
    *(FARPROC *)&moniteur = GetProcAddress(u, "MonitorFromWindow"); *(FARPROC *)&infoMoniteur = GetProcAddress(u, "GetMonitorInfoA");
    *(FARPROC *)&reduite = GetProcAddress(u, "IsIconic");
    if (!getRect || !setPos || !getStyle || !setStyle || !moniteur || !infoMoniteur || !reduite) plein = 0;
    create8 = (Create8)GetProcAddress(d, "Direct3DCreate8");
    return create8 ? RemplacerImport((void *)create8, (void *)Direct3D8) : 0;
}

static void Publier(char *nom, int pos, int etat)
{
    DWORD pid = GetCurrentProcessId(); int k;
    for (k = 0; k < 8; k++) nom[pos + k] = "0123456789ABCDEF"[(pid >> (28 - 4 * k)) & 15];
    nom[pos + 9] = (char)('0' + etat);
    CreateEventA(0, 1, 0, nom);   /* ferme par Windows a la fin du jeu */
}

/* resultats, visibles de l'exterieur (test, journal du lanceur) dans le nom de trois objets Windows :
   GladiatorsPlus-tas-<pid>-<etat>, GladiatorsPlus-titres-<pid>-<nombre> et GladiatorsPlus-ecran-<pid>-<nombre> */
BOOL __stdcall DllMain(HINSTANCE h, DWORD raison, LPVOID x)
{
    if (raison == DLL_PROCESS_ATTACH)
    {
        char tas[] = "GladiatorsPlus-tas-00000000-0", titres[] = "GladiatorsPlus-titres-00000000-0", ecran[] = "GladiatorsPlus-ecran-00000000-0";
        DisableThreadLibraryCalls(h);
        /* m et t : correctif coupe par l'utilisateur ; sans le lanceur, les deux restent actifs */
        Publier(tas, 19, Option('m') ? 9 : ReglerTas());
        Publier(titres, 22, Option('t') ? 0 : ReglerTitres());
        Publier(ecran, 21, ReglerAffichage());
    }
    return TRUE;
}
