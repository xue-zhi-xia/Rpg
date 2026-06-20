using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "DialogueSO", menuName = "Dialogue/DialogueNode")]
public class DialogueSO : ScriptableObject
{
    public DialogueLine[] lines;
    public DialogueOption[] options;

    [Header("Quest Offer (Optional)")]
    public QuestSO offerQuestOnEnd;

    [Header("Completed Quest Requirements(Optional)")]
    public QuestSO[] requiredCompletedQuests;

    [Header("Quest Turn-In(Optional)")]
    public QuestSO turnInQuestOnEnd;

    [Header("Conditional Requirements (Optional)")]
    public ActorSO[] requiredNPCs;
    public LocationSO[] requiredLocations;
    public ItemSO[] requiredItems;

    //NPC
    //物品
    //地点

    [Header("Control flags")]
    public bool removeAfterPlay;
    public List<DialogueSO> removeTheseOnPlay;


    public bool IsConditionMet()
    {
        if (requiredNPCs.Length > 0)
        {
            foreach (var npc in requiredNPCs)
            {
                if (!GameManager.Instance.DialogueHistoryTracker.HasSpokenNPC(npc))
                    return false;
            }

        }
        if (requiredLocations.Length > 0)
        {
            foreach (var location in requiredLocations)
            {
                if (!GameManager.Instance.LocationHistoryTracker.HasVisited(location))
                    return false;
            }
        }

        if(requiredItems.Length > 0)
        {
            foreach(var item in requiredItems)
            {
                if (!InventoryManager.Instance.HasItem(item))
                    return false;
            }
        }

        if(requiredCompletedQuests != null && requiredCompletedQuests.Length > 0)
        {
            foreach(var quest in requiredCompletedQuests)
            {
                if (!GameManager.Instance.QuestManager.IsQuestComplete(quest))
                    return false;
            }
        }
        return true;
    }
}

[System.Serializable]
public class DialogueLine
{
    public ActorSO speaker;
    [TextArea(3,5)]public string text;
}

[System.Serializable]
public class DialogueOption
{
    public string optionName;
    public DialogueSO nextDialogue;
    public QuestSO offerQuest;
}