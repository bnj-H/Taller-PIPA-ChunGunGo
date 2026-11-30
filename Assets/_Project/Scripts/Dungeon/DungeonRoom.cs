using System;
using System.Collections.Generic;
using UnityEngine;

public enum RoomType
{
    Start,
    Combat,
    Final
}

/// <summary>
/// Controls a single dungeon room: combat triggers, doors, and enemy encounters.
/// </summary>
public class DungeonRoom : MonoBehaviour
{
    public Vector2Int GridPos { get; private set; }
    public RoomType Type { get; private set; }
    public bool IsCleared { get; private set; }
    public bool IsDiscovered { get; private set; }
    public bool IsActiveRoom { get; private set; }

    private readonly List<DungeonDoor> doors = new List<DungeonDoor>();
    private readonly List<Health> aliveEnemies = new List<Health>();
    private GameObject enemyPrefab;
    private GameObject portalObject;
    private int enemyCount = 3;
    private Vector2 roomSize = new Vector2(24f, 16f);
    private bool combatStarted;

    public int AliveEnemyCount => aliveEnemies.Count;
    public int EnemiesDefeated { get; private set; }
    public IReadOnlyList<DungeonDoor> Doors => doors;
    private const float MinSpawnClearance = 6f;

    public void Setup(Vector2Int gridPos, RoomType type, Vector2 size, GameObject enemyPref, int enemies)
    {
        GridPos = gridPos;
        Type = type;
        roomSize = size;
        enemyPrefab = enemyPref;
        enemyCount = enemies;

        if (Type == RoomType.Start)
        {
            IsCleared = true;
            IsDiscovered = true;
        }
    }

    public void AddDoor(DungeonDoor door)
    {
        if (door != null && !doors.Contains(door))
            doors.Add(door);
    }

    public void SetPortalObject(GameObject portal)
    {
        portalObject = portal;
        if (portalObject != null)
            portalObject.SetActive(false);
    }

    public void MarkDiscovered()
    {
        IsDiscovered = true;
    }

    public void OnPlayerEnter()
    {
        // Seguridad: la sala final no debe activar combate si aún no se han limpiado todas las salas anteriores
        if (Type == RoomType.Final && DungeonManager.Instance != null && !DungeonManager.Instance.AreAllPreFinalRoomsCleared())
        {
            return;
        }

        IsActiveRoom = true;
        IsDiscovered = true;

        if (DungeonManager.Instance != null)
            DungeonManager.Instance.NotifyRoomEntered(this);

        if (!IsCleared && !combatStarted)
        {
            if (Type == RoomType.Combat || Type == RoomType.Final)
            {
                StartCombat();
            }
        }
    }

    public void OnPlayerExit()
    {
        IsActiveRoom = false;
    }

    private void StartCombat()
    {
        combatStarted = true;
        LockAllDoors();
        SpawnRoomEnemies();
    }

    public void LockAllDoors()
    {
        for (int i = 0; i < doors.Count; i++)
        {
            if (doors[i] != null) doors[i].Lock();
        }
    }

    public void UnlockAllDoors()
    {
        for (int i = 0; i < doors.Count; i++)
        {
            if (doors[i] != null) doors[i].Unlock();
        }
    }

    private void SpawnRoomEnemies()
    {
        if (enemyPrefab == null)
        {
            ClearRoom();
            return;
        }

        int count = enemyCount;
        float halfW = roomSize.x * 0.35f;
        float halfD = roomSize.y * 0.35f;
        GameObject playerObject = GameObject.FindWithTag("Player");
        Transform player = playerObject != null ? playerObject.transform : null;
        List<Vector3> taken = new List<Vector3>();

        for (int i = 0; i < count; i++)
        {
            Vector3 spawnPos = PickSpawnPosition(player, taken, halfW, halfD);
            taken.Add(spawnPos);

            GameObject enemy = Instantiate(enemyPrefab, spawnPos, Quaternion.identity, transform);
            enemy.name = $"Enemy_Room_{GridPos.x}_{GridPos.y}_{i}";

            if (Type == RoomType.Final && i == 0)
            {
                enemy.transform.localScale = Vector3.one * 1.6f;
                enemy.name = "Champion_Crab_Guard";
            }

            Health health = enemy.GetComponent<Health>();
            if (health != null)
            {
                aliveEnemies.Add(health);
                health.Died += OnEnemyDied;
            }
        }

        if (aliveEnemies.Count == 0)
        {
            ClearRoom();
        }
    }

    /// <summary>Elige un punto de aparición lejos del jugador y de los enemigos ya colocados (evita que aparezcan encima de ti al entrar).</summary>
    private Vector3 PickSpawnPosition(Transform player, List<Vector3> taken, float halfW, float halfD)
    {
        Vector3 best = transform.position + new Vector3(0f, 0.5f, 0f);
        float bestScore = float.NegativeInfinity;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector3 candidate = transform.position + new Vector3(
                UnityEngine.Random.Range(-halfW, halfW), 0.5f, UnityEngine.Random.Range(-halfD, halfD));

            float score = player != null ? Vector3.Distance(candidate, player.position) : MinSpawnClearance * 2f;
            for (int t = 0; t < taken.Count; t++)
                score = Mathf.Min(score, Vector3.Distance(candidate, taken[t]) * 2f);

            if (score >= MinSpawnClearance) return candidate;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private void OnEnemyDied(Health enemy)
    {
        if (enemy != null)
        {
            enemy.Died -= OnEnemyDied;
            aliveEnemies.Remove(enemy);
            EnemiesDefeated++;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddScore(25);
            }
        }

        if (combatStarted && aliveEnemies.Count == 0 && !IsCleared)
        {
            ClearRoom();
        }
    }

    private void ClearRoom()
    {
        IsCleared = true;
        UnlockAllDoors();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddScore(100);
        }

        if (Type == RoomType.Final && portalObject != null)
        {
            portalObject.SetActive(true);
        }

        if (DungeonManager.Instance != null)
        {
            DungeonManager.Instance.NotifyRoomCleared(this);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)
        {
            OnPlayerEnter();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player") || other.GetComponentInParent<PlayerController>() != null)
        {
            OnPlayerExit();
        }
    }
}
