using TMPro;
using UnityEngine;

public class QuestObjectiveSlot : MonoBehaviour
{
    [SerializeField] private TMP_Text objectiveText;
    [SerializeField] private TMP_Text trackingText;


    public void RefreshObjectives(string description,string progressText,bool isComplete)
    {

        objectiveText.text = description;
        trackingText.text = progressText;

        Color color = isComplete ? Color.white : Color.gray;
        objectiveText.color = color;
        trackingText.color = color;
    }
}
