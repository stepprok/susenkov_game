using UnityEngine;

[System.Serializable]
public class BusStopInfo
{
    public string stopName;          // název zastávky
    public int worldIndex;           // 1, 2 nebo 3 (část města/svět)
    public Transform spawnPoint;     // kam se hráč objeví
}