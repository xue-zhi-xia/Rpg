using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class LocationHistoryTracker : MonoBehaviour
{
    private readonly HashSet<LocationSO> locationsVisited = new HashSet<LocationSO>();


    public void RecordLocation(LocationSO locationSO)
    {
        if(locationsVisited.Add(locationSO))
            Debug.Log($"已经添加的地方:{locationSO.displayName}");
    }

    public bool HasVisited(LocationSO locationSO)
    {
        return locationsVisited.Contains(locationSO);
    }
}
