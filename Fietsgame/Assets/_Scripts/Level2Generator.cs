using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Level 2 (fietsles op het schoolplein):
///  - legt de wegstukken in willekeurige volgorde voor de speler neer (en ruimt ze achter hem op),
///  - zet willekeurig obstakels in de banen (nooit alle 3 de banen dicht),
///  - zet af en toe een verkeersbord langs de weg, met daarna 3 antwoordpoorten (1 per baan).
///    Rij onder het goede antwoord door: +1 voor dat bord. Fout: -1 voor dat bord.
///  - Level gehaald als ELK verkeersbord 'keerGoedNodig' keer goed beantwoord is.
/// Zet dit script op een leeg GameObject in de Level2-scene.
/// </summary>
public class Level2Generator : MonoBehaviour
{
    [System.Serializable]
    public class Verkeersbord
    {
        public string naam = "Nieuw bord";
        [Tooltip("Het 3D-model van het verkeersbord. Leeg laten = tijdelijk testbord met de naam erop.")]
        public GameObject bordPrefab;
        public string goedAntwoord = "Goed antwoord";
        [Tooltip("Minstens 2 foute antwoorden. Elke keer worden er 2 willekeurig gekozen.")]
        public string[] fouteAntwoorden = { "Fout antwoord 1", "Fout antwoord 2" };
        [HideInInspector] public int keerGoed;
    }

    [Header("Speler")]
    [Tooltip("Sleep hier het object van je speler in dat naar voren beweegt.")]
    public Transform speler;
    [Tooltip("X-positie van de linker, middelste en rechter baan (lees je af in Play-mode).")]
    public float[] baanX = { -3f, 0f, 3f };

    [Header("Wegstukken")]
    [Tooltip("Sleep hier Segment_A, Segment_B en Segment_C in (de prefabs).")]
    public GameObject[] wegstukken;
    [Tooltip("De Position X, Y en Z die je eerste wegstuk had toen alles goed lag.")]
    public float wegX = 0f;
    public float wegY = 0f;
    public float startZ = 0f;
    public float stukLengte = 20f;
    [Tooltip("Hoeveel wegstukken er altijd voor de speler klaarliggen.")]
    public int stukkenVooruit = 6;

    [Header("Obstakels")]
    public GameObject[] obstakels;
    [Tooltip("Afstand vanaf de start tot het eerste obstakel.")]
    public float eersteObstakel = 30f;
    [Tooltip("Minimale en maximale afstand tussen twee rijen obstakels.")]
    public Vector2 obstakelAfstand = new Vector2(9f, 16f);
    [Range(0f, 1f)] public float kansOpTweeObstakels = 0.25f;
    [Tooltip("Deze tag krijgen de obstakels (dezelfde als in level 1).")]
    public string obstakelTag = "Obstacle";

    [Header("Verkeersborden")]
    public List<Verkeersbord> verkeersborden = new List<Verkeersbord>();
    public int keerGoedNodig = 7;
    [Tooltip("Sleep hier Antwoordpoort in (de prefab).")]
    public GameObject antwoordPoortPrefab;
    [Tooltip("Hoogte van het midden van het schoolbord op de poort.")]
    public float tekstHoogte = 2.45f;
    [Tooltip("Afstand vanaf de start tot het eerste verkeersbord.")]
    public float eersteBord = 45f;
    [Tooltip("Minimale en maximale afstand tussen twee verkeersborden.")]
    public Vector2 bordAfstand = new Vector2(55f, 75f);
    [Tooltip("Afstand van het verkeersbord tot de antwoordpoorten.")]
    public float bordTotPoorten = 22f;
    [Tooltip("Hoe ver rechts van de rechterbaan het verkeersbord staat.")]
    public float bordNaastWeg = 2.8f;

    [Header("Tekst in beeld (optioneel)")]
    [Tooltip("Een TextMeshPro-tekst in je UI voor de voortgang, bijv. 'Verkeersborden: 3/21'.")]
    public TMP_Text voortgangTekst;
    [Tooltip("Een TextMeshPro-tekst in je UI voor 'Goed!' / 'Fout!'.")]
    public TMP_Text meldingTekst;
    public float meldingDuur = 2f;

    [Header("Als het level gehaald is")]
    [Tooltip("Naam van de scene die daarna geladen wordt (leeg = niets laden).")]
    public string volgendeScene = "";
    public float wachtVoorVolgendeScene = 3f;

    [Header("Extra acties (optioneel, bijv. geluid of leven eraf)")]
    public UnityEvent bijGoedAntwoord;
    public UnityEvent bijFoutAntwoord;
    public UnityEvent bijLevelGehaald;

    private class Vraag
    {
        public Verkeersbord bord;
        public float poortZ;
        public int goedeBaan;
        public string[] antwoorden;
        public TextMeshPro[] teksten;
        public bool klaar;
    }

    private struct Geplaatst
    {
        public GameObject obj;
        public float z;
    }

    private readonly List<Geplaatst> geplaatst = new List<Geplaatst>();
    private readonly List<Vraag> vragen = new List<Vraag>();
    private float volgendStukZ, volgendObstakelZ, volgendBordZ;
    private int vorigStuk = -1;
    private Verkeersbord vorigBord;
    private bool gehaald;
    private float meldingTot;

    // Standaard-borden als je het script net toevoegt (pas ze gerust aan in de Inspector).
    private void Reset()
    {
        verkeersborden = new List<Verkeersbord>
        {
            new Verkeersbord { naam = "Voorrang verlenen", goedAntwoord = "Voorrang geven",
                fouteAntwoorden = new[] { "Gewoon doorrijden", "Harder fietsen", "Toeteren" } },
            new Verkeersbord { naam = "Stop", goedAntwoord = "Stoppen",
                fouteAntwoorden = new[] { "Langzaam doorrijden", "Harder fietsen", "Omkeren" } },
            new Verkeersbord { naam = "Verboden in te rijden", goedAntwoord = "Hier niet in",
                fouteAntwoorden = new[] { "Hier naar binnen", "Alleen fietsen", "Parkeren" } },
        };
    }

    private void Start()
    {
        if (speler == null)
        {
            Debug.LogError("Level2Generator: sleep je speler in het veld 'Speler'.");
            enabled = false;
            return;
        }
        foreach (var b in verkeersborden) b.keerGoed = 0;
        // poorten en verkeersborden horen niet in de obstakel-lijst: die komen alleen als vraag (3 naast elkaar)
        if (obstakels != null)
        {
            var schoon = new List<GameObject>();
            foreach (var o in obstakels)
            {
                bool isBord = o == null || o == antwoordPoortPrefab || o.name.Contains("Antwoordpoort") ||
                              verkeersborden.Exists(b => b.bordPrefab == o);
                if (isBord) { if (o != null) Debug.LogWarning("Level2Generator: '" + o.name + "' staat in de obstakel-lijst en wordt overgeslagen."); }
                else schoon.Add(o);
            }
            obstakels = schoon.ToArray();
        }
        volgendStukZ = startZ;
        volgendObstakelZ = startZ + eersteObstakel;
        volgendBordZ = startZ + eersteBord;
        if (meldingTekst != null) meldingTekst.text = "";
        ToonVoortgang();
        Update();
    }

    private void Update()
    {
        float z = speler.position.z;

        // 1. wegstukken bijleggen en de wereld vullen tot het einde van het laatste stuk
        while (wegstukken != null && wegstukken.Length > 0 && volgendStukZ < z + stukkenVooruit * stukLengte)
        {
            LegWegstuk(volgendStukZ);
            volgendStukZ += stukLengte;
            VulTot(volgendStukZ);
        }

        // 2. antwoorden controleren als de speler door de poorten rijdt
        foreach (var v in vragen)
        {
            if (!v.klaar && z >= v.poortZ) Controleer(v);
        }
        vragen.RemoveAll(v => v.klaar);

        // 3. opruimen wat ver achter de speler ligt
        for (int i = geplaatst.Count - 1; i >= 0; i--)
        {
            if (geplaatst[i].z < z - stukLengte * 2f)
            {
                if (geplaatst[i].obj != null) Destroy(geplaatst[i].obj);
                geplaatst.RemoveAt(i);
            }
        }

        if (meldingTekst != null && meldingTekst.text != "" && Time.time > meldingTot) meldingTekst.text = "";
    }

    // ------------------------------------------------------------------ weg
    private void LegWegstuk(float z)
    {
        int i = Random.Range(0, wegstukken.Length);
        if (wegstukken.Length > 1 && i == vorigStuk) i = (i + Random.Range(1, wegstukken.Length)) % wegstukken.Length;
        vorigStuk = i;
        var stuk = Instantiate(wegstukken[i], new Vector3(wegX, wegY, z), Quaternion.identity, transform);
        Onthoud(stuk, z + stukLengte);
    }

    private void VulTot(float totZ)
    {
        while (true)
        {
            bool bordEerst = AlleBordenKlaar() == false && verkeersborden.Count > 0 && volgendBordZ <= volgendObstakelZ;
            float volgende = bordEerst ? volgendBordZ : volgendObstakelZ;
            if (volgende > totZ) break;

            if (bordEerst)
            {
                ZetVraagNeer(volgendBordZ);
                float vrijTot = volgendBordZ + bordTotPoorten + 8f;   // geen obstakels rond bord en poorten
                if (volgendObstakelZ < vrijTot) volgendObstakelZ = vrijTot;
                volgendBordZ += Random.Range(bordAfstand.x, bordAfstand.y);
            }
            else
            {
                ZetObstakelsNeer(volgendObstakelZ);
                volgendObstakelZ += Random.Range(obstakelAfstand.x, obstakelAfstand.y);
                // niet vlak voor een bord beginnen
                if (verkeersborden.Count > 0 && !AlleBordenKlaar() &&
                    volgendObstakelZ > volgendBordZ - 6f && volgendObstakelZ < volgendBordZ + bordTotPoorten + 8f)
                    volgendObstakelZ = volgendBordZ + bordTotPoorten + 8f;
            }
        }
    }

    // ------------------------------------------------------------------ obstakels
    private void ZetObstakelsNeer(float z)
    {
        if (obstakels == null || obstakels.Length == 0) return;
        int aantal = Random.value < kansOpTweeObstakels ? 2 : 1;
        var banen = new List<int> { 0, 1, 2 };
        for (int n = 0; n < aantal; n++)
        {
            int k = Random.Range(0, banen.Count);
            int baan = banen[k];
            banen.RemoveAt(k);
            var prefab = obstakels[Random.Range(0, obstakels.Length)];
            var o = Instantiate(prefab, new Vector3(baanX[baan], wegY, z), Quaternion.Euler(0, Random.Range(-25f, 25f), 0), transform);
            if (o.GetComponentInChildren<Collider>() == null) o.AddComponent<BoxCollider>();
            if (!string.IsNullOrEmpty(obstakelTag))
            {
                try { o.tag = obstakelTag; } catch (UnityException) { Debug.LogWarning("Tag '" + obstakelTag + "' bestaat niet."); }
            }
            Onthoud(o, z);
        }
    }

    // ------------------------------------------------------------------ verkeersborden + antwoorden
    private bool AlleBordenKlaar()
    {
        if (verkeersborden.Count == 0) return false;
        foreach (var b in verkeersborden) if (b.keerGoed < keerGoedNodig) return false;
        return true;
    }

    private Verkeersbord KiesBord()
    {
        var kandidaten = verkeersborden.FindAll(b => b.keerGoed < keerGoedNodig);
        if (kandidaten.Count == 0) return null;
        if (kandidaten.Count > 1) kandidaten.Remove(vorigBord);
        return kandidaten[Random.Range(0, kandidaten.Count)];
    }

    private void ZetVraagNeer(float z)
    {
        var bord = KiesBord();
        if (bord == null) return;
        vorigBord = bord;

        // het verkeersbord rechts naast de weg
        var bordPos = new Vector3(baanX[2] + bordNaastWeg, wegY, z);
        GameObject bordObj = bord.bordPrefab != null
            ? Instantiate(bord.bordPrefab, bordPos, Quaternion.identity, transform)
            : MaakTestbord(bord.naam, bordPos);
        Onthoud(bordObj, z);

        // antwoorden husselen: 1 goed + 2 willekeurige foute
        var fout = new List<string>(bord.fouteAntwoorden);
        while (fout.Count < 2) fout.Add("?");
        var antwoorden = new string[3];
        int goedeBaan = Random.Range(0, 3);
        for (int i = 0; i < 3; i++)
        {
            if (i == goedeBaan) { antwoorden[i] = bord.goedAntwoord; continue; }
            int k = Random.Range(0, fout.Count);
            antwoorden[i] = fout[k];
            fout.RemoveAt(k);
        }

        float poortZ = z + bordTotPoorten;
        var teksten = new TextMeshPro[3];
        for (int i = 0; i < 3; i++)
        {
            var pos = new Vector3(baanX[i], wegY, poortZ);
            GameObject poort = antwoordPoortPrefab != null
                ? Instantiate(antwoordPoortPrefab, pos, Quaternion.identity, transform)
                : MaakTestpoort(pos);
            foreach (var c in poort.GetComponentsInChildren<Collider>()) Destroy(c);   // je rijdt er gewoon onderdoor
            teksten[i] = MaakTekst(poort.transform, antwoorden[i], new Vector3(0, tekstHoogte, -0.07f), new Vector2(2.3f, 0.75f));
            Onthoud(poort, poortZ);
        }
        vragen.Add(new Vraag { bord = bord, poortZ = poortZ, goedeBaan = goedeBaan, antwoorden = antwoorden, teksten = teksten });
    }

    private void Controleer(Vraag v)
    {
        v.klaar = true;
        if (gehaald) return;
        int baan = DichtstbijzijndeBaan(speler.position.x);
        bool goed = baan == v.goedeBaan;
        if (goed)
        {
            v.bord.keerGoed = Mathf.Min(v.bord.keerGoed + 1, keerGoedNodig);
            Melding("Goed! " + v.bord.naam + " " + v.bord.keerGoed + "/" + keerGoedNodig, new Color(0.3f, 0.9f, 0.3f));
            bijGoedAntwoord?.Invoke();
        }
        else
        {
            v.bord.keerGoed = Mathf.Max(v.bord.keerGoed - 1, 0);
            Melding("Fout! Het goede antwoord was: " + v.antwoorden[v.goedeBaan], new Color(1f, 0.35f, 0.3f));
            bijFoutAntwoord?.Invoke();
        }
        for (int i = 0; i < 3; i++)
        {
            if (v.teksten[i] == null) continue;
            v.teksten[i].color = i == v.goedeBaan ? new Color(0.5f, 1f, 0.5f) : new Color(1f, 0.6f, 0.6f);
        }
        ToonVoortgang();

        if (AlleBordenKlaar())
        {
            gehaald = true;
            Melding("Level gehaald!", new Color(1f, 0.85f, 0.2f), 999f);
            bijLevelGehaald?.Invoke();
            if (!string.IsNullOrEmpty(volgendeScene)) Invoke(nameof(LaadVolgende), wachtVoorVolgendeScene);
        }
    }

    private void LaadVolgende()
    {
        SceneManager.LoadScene(volgendeScene);
    }

    private int DichtstbijzijndeBaan(float x)
    {
        int beste = 0;
        for (int i = 1; i < baanX.Length; i++)
            if (Mathf.Abs(baanX[i] - x) < Mathf.Abs(baanX[beste] - x)) beste = i;
        return beste;
    }

    // ------------------------------------------------------------------ tekst in beeld
    private void ToonVoortgang()
    {
        if (voortgangTekst == null) return;
        int totaal = 0;
        foreach (var b in verkeersborden) totaal += Mathf.Min(b.keerGoed, keerGoedNodig);
        voortgangTekst.text = "Verkeersborden: " + totaal + "/" + (verkeersborden.Count * keerGoedNodig);
    }

    private void Melding(string tekst, Color kleur, float duur = -1f)
    {
        if (meldingTekst == null) { Debug.Log(tekst); return; }
        meldingTekst.text = tekst;
        meldingTekst.color = kleur;
        meldingTot = Time.time + (duur > 0 ? duur : meldingDuur);
    }

    // ------------------------------------------------------------------ hulpjes
    private void Onthoud(GameObject o, float z)
    {
        geplaatst.Add(new Geplaatst { obj = o, z = z });
    }

    private static TextMeshPro MaakTekst(Transform ouder, string tekst, Vector3 lokaal, Vector2 maat)
    {
        var go = new GameObject("Antwoord");
        go.transform.SetParent(ouder, false);
        go.transform.localPosition = lokaal;
        var t = go.AddComponent<TextMeshPro>();
        t.text = tekst;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true;
        t.fontSizeMin = 1f;
        t.fontSizeMax = 6f;
        t.color = Color.white;
        t.rectTransform.sizeDelta = maat;
        return t;
    }

    private GameObject Blok(PrimitiveType type, Transform ouder, Vector3 pos, Vector3 schaal, Color kleur)
    {
        var g = GameObject.CreatePrimitive(type);
        Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(ouder, false);
        g.transform.localPosition = pos;
        g.transform.localScale = schaal;
        var r = g.GetComponent<Renderer>();
        r.material.color = kleur;
        return g;
    }

    // tijdelijk verkeersbord tot de echte borden er zijn
    private GameObject MaakTestbord(string naam, Vector3 pos)
    {
        var root = new GameObject("Testbord_" + naam);
        root.transform.SetParent(transform, false);
        root.transform.position = pos;
        Blok(PrimitiveType.Cylinder, root.transform, new Vector3(0, 1.1f, 0), new Vector3(0.08f, 1.1f, 0.08f), Color.gray);
        var schijf = Blok(PrimitiveType.Cylinder, root.transform, new Vector3(0, 2.5f, 0), new Vector3(1.1f, 0.03f, 1.1f), Color.white);
        schijf.transform.localRotation = Quaternion.Euler(90, 0, 0);
        Blok(PrimitiveType.Cylinder, root.transform, new Vector3(0, 2.5f, 0.02f), new Vector3(1.25f, 0.02f, 1.25f), Color.red)
            .transform.localRotation = Quaternion.Euler(90, 0, 0);
        var t = MaakTekst(root.transform, naam, new Vector3(0, 2.5f, -0.06f), new Vector2(1.0f, 0.8f));
        t.color = Color.black;
        t.fontSizeMax = 3f;
        return root;
    }

    // tijdelijke poort als er (nog) geen Antwoordpoort-prefab is
    private GameObject MaakTestpoort(Vector3 pos)
    {
        var root = new GameObject("Testpoort");
        root.transform.SetParent(transform, false);
        root.transform.position = pos;
        foreach (float s in new[] { -1.3f, 1.3f })
            Blok(PrimitiveType.Cube, root.transform, new Vector3(s, 1.5f, 0), new Vector3(0.12f, 3f, 0.12f), Color.white);
        Blok(PrimitiveType.Cube, root.transform, new Vector3(0, tekstHoogte, 0), new Vector3(2.55f, 0.9f, 0.06f), new Color(0.16f, 0.33f, 0.27f));
        return root;
    }
}
