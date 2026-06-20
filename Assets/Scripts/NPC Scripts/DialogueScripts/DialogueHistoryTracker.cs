using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DialogueHistoryTracker : MonoBehaviour
{
    private readonly HashSet<ActorSO> spokenNPCs = new HashSet<ActorSO>();


    public void RecordNPC(ActorSO actorSO)
    {
        spokenNPCs.Add(actorSO);
        Debug.Log($"刚才说话的人:{actorSO.actorName}");
    }

    public bool HasSpokenNPC(ActorSO actorSO)
    {
        return spokenNPCs.Contains(actorSO);
    }
}
