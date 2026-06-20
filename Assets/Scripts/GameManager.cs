using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    public DialogueManager DialogueManager;
    public DialogueHistoryTracker DialogueHistoryTracker;
    public LocationHistoryTracker LocationHistoryTracker;
    public QuestManager QuestManager;

    [Header("Persitent Objects")]
    public GameObject[] persistentObjects;

    public void Awake()
    {
        if(Instance != null)
        {
            CleanUpAndDestroy();
            return;
               
        }
        else
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            MarkPersistentObjects();
        }
        
    }

    //标记持久化对象喵
    private void MarkPersistentObjects()
    {
        foreach  (Object obj in persistentObjects)
        {
            if(obj != null)
            {
                DontDestroyOnLoad(obj);
            }
        }
    }

    private void CleanUpAndDestroy()
    {
        foreach (Object obj in persistentObjects)
        {
            Destroy(obj);
        }
        Destroy(gameObject);
    }
}
