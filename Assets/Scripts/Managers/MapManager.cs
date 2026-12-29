using UnityEngine;
using System.Collections.Generic;

public class MapManager : MonoBehaviour
{
    private static readonly Quaternion TileRotation = Quaternion.Euler(0f, 90f, 0f);

    [Header("Floor tiles config")]
    [SerializeField] int maxLevelWithDesert = 4;
    [SerializeField] int maxLevelWithGrass = 8;
    [SerializeField] private GameObject desertTilePrefab;
    [SerializeField] private GameObject grassTilePrefab;
    [SerializeField] private GameObject caveTilePrefab;
    [Tooltip("Tiles que se generan detrás del tren al empezar la run, para que no se vea el vacío.")]
    [SerializeField, Range(0, 2)] private int tilesBehindAtStart = 2;
    private GameObject currentTile;

    [Header("Level end")]
    [Tooltip("Segundos entre el fin del timer y la llegada del Entrance a la locomotora. " +
             "El tile de fin y su comportamiento se configuran por nivel en CinematicSystem.")]
    [SerializeField] private float arrivalDelayAfterRunEnd = 0.5f;

    [Header("Runtime")]
    [SerializeField] private Vector3 endLocation;
    private Vector3 fixedEndLoc;
    [SerializeField] private Transform startLocation;
    [SerializeField] private List<MapTile> tilesMap;
    [SerializeField] private MapTile head;
    [SerializeField] private GameObject deathWall;

    private bool initialized = false;
    public bool IsInitialized => initialized;

    private LevelEndTransitionConfig endConfig;
    private LevelEndTile endTilePrefab;
    private GameObject continueTilePrefab;  
    private LevelEndTile endTileInstance;
    private bool endTileSpawned;
    private SceneRunController runController;

    private float scrollMultiplier = 1f;

    public void SetScrollMultiplier(float multiplier) => scrollMultiplier = Mathf.Clamp01(multiplier);

    private void OnEnable() => EventBus.Subscribe<OnRunEndedEvent>(OnRunEnded);
    private void OnDisable() => EventBus.Unsubscribe<OnRunEndedEvent>(OnRunEnded);

    public GameObject GetTilePrefab(TileBiome biome) => biome switch
    {
        TileBiome.Desert => desertTilePrefab,
        TileBiome.Grass => grassTilePrefab,
        TileBiome.Cave => caveTilePrefab,
        _ => desertTilePrefab
    };

    public void Initialize(Transform startLocation)
    {
        this.startLocation = startLocation;

        endLocation = RunManager.Instance.TrainTail.position;
        fixedEndLoc = new Vector3(endLocation.x, 0f, endLocation.z);

        var sessionConfigRef = ServiceLocator.Get<SessionConfig>();
        int level = sessionConfigRef.CurrentLevel;

        if (level <= maxLevelWithDesert)
        {
            currentTile = desertTilePrefab;
        }
        else if (level > maxLevelWithDesert && level < maxLevelWithGrass)
        {
            currentTile = grassTilePrefab;
        }
        else
        {
            currentTile = caveTilePrefab;
        }


        endConfig = ServiceLocator.Get<CinematicSystem>().GetCurrentConfig();
        endTilePrefab = endConfig != null ? endConfig.endTile : null;
        continueTilePrefab = endConfig != null && endConfig.style == LevelEndStyle.PassThrough
            ? GetTilePrefab(endConfig.continueWith)
            : null;


        for (int i = 0; i < RunManager.Instance.ActiveWagons.Count + 3 + tilesBehindAtStart; i++)
        {
            GenerateMap();
        }

        tilesMap[0].transform.position = new Vector3(
            fixedEndLoc.x - tilesMap[0].Offset * tilesBehindAtStart,
            tilesMap[0].transform.position.y,
            fixedEndLoc.z);

        for (int i = 1; i < tilesMap.Count; i++)
        {
            if (!tilesMap[i].IsMapHead)
            {
                if (tilesMap[i] is TileChange changingTale)
                {
                    changingTale.SetUpWithMesh(tilesMap[i - 1].Tail);
                }
                tilesMap[i].SnapToHead();
            }
        }

        GameObject.Instantiate(deathWall, new Vector3(endLocation.x - tilesMap[0].Offset * 3, endLocation.y, endLocation.z), Quaternion.Euler(0, 0, 0));
        initialized = true;
    }

    void Update()
    {
        if (!initialized) return;

        MoveTiles();

        if (endTileSpawned) SyncTimerToEndTile();
        else TryScheduleEndTile();

        if (scrollMultiplier > 0f)
            RecycleTile();
    }

    void MoveTiles()
    {
        float speed = RunManager.Instance.TrainSpeed * scrollMultiplier;

        foreach (MapTile tile in tilesMap)
        {
            tile.MoveHead(fixedEndLoc - tilesMap[0].OffsetVect * 4, speed);
            tile.Move();
        }
    }

    void RecycleTile()
    {
        if (tilesMap.Count == 0) return;
        if (head.Tail.position.x > endLocation.x - tilesMap[0].Offset * 3) return;

        MapTile old = head;
        tilesMap.RemoveAt(0);
        MapTile last = tilesMap[tilesMap.Count - 1];

        head = tilesMap[0];
        head.SetTail();

        if (endTileSpawned && continueTilePrefab != null)
        {
            tilesMap.Add(CreateChainedTile(continueTilePrefab, last, true));
            Destroy(old.gameObject);
        }
        else
        {
            old.SetUp(last.Tail);
            old.SnapToHead();
            tilesMap.Add(old);

            if (endTileSpawned)
                old.gameObject.SetActive(false);
        }
    }

    void GenerateMap()
    {
        Vector3 spawnPosition;
        if (tilesMap.Count == 0)
            spawnPosition = new Vector3(0, 0, 0);
        else
            spawnPosition = tilesMap[tilesMap.Count - 1].Tail.position;

        GameObject tile = Instantiate(currentTile, spawnPosition, TileRotation);
        MapTile mapTile = tile.GetComponent<MapTile>();

        if (tilesMap.Count == 0)
        {
            mapTile.SetTail();
            head = mapTile;
        }
        else
        {
            mapTile.SetUp(tilesMap[tilesMap.Count - 1].Tail);
        }

        tilesMap.Add(mapTile);
    }

    private MapTile CreateChainedTile(GameObject prefab, MapTile last, bool randomizeMesh)
    {
        GameObject obj = Instantiate(prefab, last.Tail.position, TileRotation);
        MapTile tile = obj.GetComponent<MapTile>();

        tile.SetUp(last.Tail);
        if (randomizeMesh && tile is TileChange change)
            change.SetUpWithMesh(last.Tail);

        tile.SnapToHead();
        return tile;
    }



    private bool TryGetRunController()
    {
        if (runController == null)
            runController = ServiceLocator.Get<SceneRunController>();
        return runController != null;
    }

    private float LocomotiveX =>
        RunManager.Instance.LocomotiveBrain != null
            ? RunManager.Instance.LocomotiveBrain.transform.position.x
            : endLocation.x;

    private void TryScheduleEndTile()
    {
        if (endTilePrefab == null || !TryGetRunController()) return;

        float speed = RunManager.Instance.TrainSpeed;
        if (speed <= 0.01f) return;

        float timeToArrive = EstimateEntranceDistanceIfSpawnedNow() / speed;

        if (runController.RemainingTime + arrivalDelayAfterRunEnd <= timeToArrive)
            SpawnEndTile();
    }


    private float EstimateEntranceDistanceIfSpawnedNow()
    {
        MapTile prefabTile = endTilePrefab.GetComponent<MapTile>();
        Vector3 followOffset = prefabTile != null && prefabTile.Tail != null
            ? TileRotation * prefabTile.ComputeLocalFollowOffset()
            : Vector3.zero;

        Vector3 tilePos = tilesMap[tilesMap.Count - 1].Tail.position + followOffset;
        Vector3 entrancePos = tilePos + TileRotation * endTilePrefab.LocalEntranceOffset;

        return Mathf.Max(0f, entrancePos.x - LocomotiveX);
    }

    private void SpawnEndTile()
    {
        if (endTileSpawned || endTilePrefab == null || tilesMap.Count == 0) return;
        endTileSpawned = true;

        if (endTilePrefab.GetComponent<MapTile>() == null)
        {
            Debug.LogError("[MapManager] El prefab de fin de nivel no tiene MapTile.");
            return;
        }

        MapTile endTile = CreateChainedTile(endTilePrefab.gameObject, tilesMap[tilesMap.Count - 1], false);

        if (endTile is TileChange)
            Debug.LogWarning("[MapManager] El tile de fin usa MapChangingTile: usá MapTile.");

        endTileInstance = endTile.GetComponent<LevelEndTile>();
        tilesMap.Add(endTile);
    }


    private void SyncTimerToEndTile()
    {
        if (endTileInstance == null || endTileInstance.Entrance == null || !TryGetRunController()) return;

        float speed = RunManager.Instance.TrainSpeed;
        if (speed <= 0.01f) return;

        float distance = endTileInstance.Entrance.position.x - LocomotiveX;
        runController.SyncTimeUntilEnd(distance / speed - arrivalDelayAfterRunEnd);
    }

    private void OnRunEnded(OnRunEndedEvent evt)
    {

        if (evt.Result == RunResult.Victory)
        {
            SpawnEndTile();
        }
            
    }
}