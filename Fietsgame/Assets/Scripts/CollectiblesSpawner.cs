using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CollectiblesSpawner : MonoBehaviour
{
    [Header("Collectibles")]
    public GameObject[] collectiblePrefabs;

    [Header("Timing")]
    [Tooltip("Seconden tot het eerste onderdeel verschijnt")]
    public float firstSpawnDelay = 8f;
    [Tooltip("Seconden tussen twee onderdelen (geteld vanaf het moment dat het vorige gepakt of gemist is)")]
    public float spawnDelay = 20f;
    [Tooltip("Als een plek geblokkeerd is: zo vaak opnieuw proberen (seconden)")]
    public float retryInterval = 0.5f;

    [Header("Spawn Settings")]
    public float spawnDistanceAhead = 40f;
    public float safeCheckRadius = 2.0f; // Increase this if it still spawns too close to trees
    public string obstacleTag = "Obstacle"; // Set this to "Obstacle" in the Inspector
    [Tooltip("Tag van het pad waar je op kunt lopen")]
    public string groundTag = "Ground";
    [Tooltip("Afstanden (meter vóór het onderdeel) waar ook pad onder moet liggen")]
    public float[] pathCheckOffsets = { 0f, 3f, 6f };
    [Tooltip("Hoogte boven de speler waarvandaan omlaag gekeken wordt naar pad en obstakels")]
    public float rayStartHeight = 4f;
    [Tooltip("Zo ver vóór het onderdeel mag geen obstakel in de baan staan")]
    public float clearAhead = 5f;
    [Tooltip("Zo ver achter het onderdeel mag geen obstakel in de baan staan")]
    public float clearBehind = 2f;
    [Tooltip("Objecten met deze naam tellen ook als obstakel als ze geen collider hebben (zoals de boomstam in de tutorial)")]
    public string[] obstacleNamesWithoutCollider = { "boomstam" };
    [Tooltip("Tot deze afstand tot de speler blijft het spawner controleren of de plek nog vrij is")]
    public float recheckUntilDistance = 12f;
    [Tooltip("Schrijf in de Console wat de spawner controleert (handig om te testen)")]
    public bool logChecks = true;
    [Tooltip("Hoe ver een onderdeel achter de speler mag liggen voordat het als gemist telt")]
    public float missedDistanceBehind = 5f;

    [Header("Lane & Player References")]
    public Transform[] laneMarkers;
    public Transform player;

    // Onderdelen die nog moeten komen. Een gemist onderdeel gaat achteraan terug in de rij.
    private readonly Queue<GameObject> toSpawn = new Queue<GameObject>();

    // Zichtbare obstakels zonder collider: die ziet de physics niet, dus checken we hun model
    private readonly List<Renderer> obstaclesWithoutCollider = new List<Renderer>();
    private float lastRendererScan = -999f;

    private void Start()
    {
        if (collectiblePrefabs == null || collectiblePrefabs.Length == 0) return;
        if (player == null) return;

        System.Array.Sort(laneMarkers, (a, b) => a.position.x.CompareTo(b.position.x));

        ShuffleCollectibles();
        foreach (var prefab in collectiblePrefabs)
            toSpawn.Enqueue(prefab);

        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        yield return new WaitForSeconds(firstSpawnDelay);

        while (toSpawn.Count > 0)
        {
            GameObject prefab = toSpawn.Dequeue();

            // Blijf proberen tot er een vrije plek is, zodat er nooit een onderdeel wordt overgeslagen
            GameObject item;
            while ((item = TrySpawn(prefab)) == null)
                yield return new WaitForSeconds(retryInterval);

            // Wacht tot het onderdeel gepakt is (dan is het vernietigd) of gemist
            while (item != null && item.transform.position.z > player.position.z - missedDistanceBehind)
            {
                // Vangnet: zolang de speler nog ver genoeg weg is, blijven controleren of de plek
                // nog vrij is (er kan later nog iets verschenen zijn). Zo niet: naar een andere baan.
                if (item.transform.position.z > player.position.z + recheckUntilDistance
                    && IsBlocked(item.transform.position, out string reason))
                {
                    if (logChecks) Debug.LogWarning($"Spawner: '{prefab.name}' staat toch fout ({reason}), wordt verplaatst.", item);

                    if (!MoveToFreeLane(item))
                    {
                        Destroy(item);
                        item = null;
                        while ((item = TrySpawn(prefab)) == null)
                            yield return new WaitForSeconds(retryInterval);
                    }
                }
                yield return null;
            }

            if (item != null)
            {
                // Gemist: weghalen en later nog een keer aanbieden
                Destroy(item);
                toSpawn.Enqueue(prefab);
            }

            if (toSpawn.Count > 0)
                yield return new WaitForSeconds(spawnDelay);
        }
    }

    private GameObject TrySpawn(GameObject prefab)
    {
        // Probeer de banen in willekeurige volgorde
        int start = Random.Range(0, laneMarkers.Length);
        for (int i = 0; i < laneMarkers.Length; i++)
        {
            Transform lane = laneMarkers[(start + i) % laneMarkers.Length];

            Vector3 spawnPos = new Vector3(
                lane.position.x,
                player.position.y + 1.2f,
                player.position.z + spawnDistanceAhead
            );

            if (IsBlocked(spawnPos, out string reason))
            {
                if (logChecks) Debug.Log($"Spawner: baan {lane.name} bij z={spawnPos.z:F0} afgekeurd: {reason}");
                continue;
            }

            GameObject item = Instantiate(prefab, spawnPos, Quaternion.identity);
            item.AddComponent<CollectiblePickup>();
            if (logChecks) Debug.Log($"Spawner: '{prefab.name}' geplaatst op {spawnPos}. Dichtbij: {DescribeNearby(spawnPos)}", item);
            return item;
        }

        return null;
    }

    // Zet een onderdeel in een andere vrije baan op dezelfde afstand
    private bool MoveToFreeLane(GameObject item)
    {
        Vector3 pos = item.transform.position;
        foreach (Transform lane in laneMarkers)
        {
            Vector3 p = new Vector3(lane.position.x, pos.y, pos.z);
            if (Mathf.Approximately(p.x, pos.x)) continue;
            if (IsBlocked(p, out _)) continue;

            item.transform.position = p;
            var rotator = item.GetComponentInChildren<CollectibleRotator>();
            if (rotator != null) rotator.transformX = p.x; // anders zet de rotator hem terug
            return true;
        }
        return false;
    }

    private bool IsBlocked(Vector3 position, out string reason)
    {
        // 1. Er moet pad (Ground) onder liggen: op de plek zelf en een stukje ervoor,
        //    zodat het onderdeel niet naast het pad of op een afgesloten baan ligt.
        for (int i = 0; i < pathCheckOffsets.Length; i++)
        {
            Vector3 p = position + Vector3.back * pathCheckOffsets[i];
            if (!HasPathBelow(p, out Collider obstacle))
            {
                reason = $"geen pad {pathCheckOffsets[i]}m ervoor";
                return true;
            }
            if (obstacle != null)
            {
                reason = $"'{obstacle.name}' {pathCheckOffsets[i]}m ervoor (van boven gezien)";
                return true;
            }
        }

        // 2. Geen obstakel in een blok rond de plek (vooral van voren, waar je aan komt lopen)
        Vector3 center = position + Vector3.back * (clearAhead - clearBehind) * 0.5f;
        Vector3 halfExtents = new Vector3(safeCheckRadius, safeCheckRadius + 1f, (clearAhead + clearBehind) * 0.5f);
        foreach (var col in Physics.OverlapBox(center, halfExtents, Quaternion.identity, ~0, QueryTriggerInteraction.Collide))
        {
            if (IsObstacle(col))
            {
                reason = $"'{col.name}' in de buurt";
                return true;
            }
        }

        // 3. Obstakels zonder collider, op basis van hun model
        Bounds area = new Bounds(center, halfExtents * 2f);
        foreach (var r in GetObstaclesWithoutCollider())
        {
            if (r != null && r.enabled && r.gameObject.activeInHierarchy && r.bounds.Intersects(area))
            {
                reason = $"'{r.name}' (zonder collider) in de buurt";
                return true;
            }
        }

        reason = null;
        return false;
    }

    // Zoekt (hooguit eens per 2 seconden) alle zichtbare obstakels zonder collider op
    private List<Renderer> GetObstaclesWithoutCollider()
    {
        if (Time.time - lastRendererScan < 2f) return obstaclesWithoutCollider;
        lastRendererScan = Time.time;

        obstaclesWithoutCollider.Clear();
        if (obstacleNamesWithoutCollider == null || obstacleNamesWithoutCollider.Length == 0)
            return obstaclesWithoutCollider;

        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.GetComponent<Collider>() != null) continue; // die vindt de physics al
            foreach (var n in obstacleNamesWithoutCollider)
            {
                if (r.name.StartsWith(n, System.StringComparison.OrdinalIgnoreCase))
                {
                    obstaclesWithoutCollider.Add(r);
                    break;
                }
            }
        }
        return obstaclesWithoutCollider;
    }

    // Een collider telt als obstakel als hij zelf, of een object erboven, de Obstacle-tag heeft
    // (bij sommige obstakels zit de tag op een ander object dan de collider).
    private bool IsObstacle(Collider col)
    {
        if (col.GetComponentInParent<CollectiblePickup>() != null) return false; // andere onderdelen
        for (Transform t = col.transform; t != null; t = t.parent)
        {
            if (t.CompareTag(obstacleTag)) return true;
        }
        return false;
    }

    // Schiet een straal van boven naar beneden. Zo worden ook grote mesh-colliders
    // (zoals de boomstam) gevonden, waar een OverlapSphere middenin niets ziet.
    private bool HasPathBelow(Vector3 point, out Collider obstacle)
    {
        obstacle = null;
        bool ground = false;
        // Start net boven springhoogte, zodat boomkruinen boven het pad niet meetellen
        Vector3 origin = new Vector3(point.x, player.position.y + rayStartHeight, point.z);

        foreach (var hit in Physics.RaycastAll(origin, Vector3.down, rayStartHeight + 10f, ~0, QueryTriggerInteraction.Collide))
        {
            if (IsObstacle(hit.collider)) obstacle = hit.collider;
            else if (hit.collider.CompareTag(groundTag)) ground = true;
        }
        return ground;
    }

    // Voor de Console: welke colliders liggen er rond deze plek
    private string DescribeNearby(Vector3 position)
    {
        var parts = new List<string>();
        foreach (var col in Physics.OverlapSphere(position, 4f, ~0, QueryTriggerInteraction.Collide))
        {
            if (col.GetComponentInParent<CollectiblePickup>() != null) continue;
            parts.Add($"{col.name} [{col.tag}, {col.GetType().Name}]");
        }
        return parts.Count == 0 ? "niets" : string.Join(", ", parts);
    }

    private void ShuffleCollectibles()
    {
        for (int i = collectiblePrefabs.Length - 1; i > 0; i--)
        {
            int rand = Random.Range(0, i + 1);
            var temp = collectiblePrefabs[i];
            collectiblePrefabs[i] = collectiblePrefabs[rand];
            collectiblePrefabs[rand] = temp;
        }
    }
}
