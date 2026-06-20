using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class DialogueManager : MonoBehaviour
{

    [Header("UI References")]
    public CanvasGroup canvasGroup;
    public Image portrait;
    public TMP_Text actorName;
    public TMP_Text dialogueText;
    public Button[] choiceButton;

    public bool isDialogueActive;

    private DialogueSO currentDialogue;
    private int dialogueIndex;

    private float lastDialogueEndTime;
    private float dialogueCooldown = .1f;

    private void Awake()
    {

        canvasGroup.alpha = 0;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        foreach (var button in choiceButton)
            button.gameObject.SetActive(false);
    }

    public bool CanStartDialogue()
    {
        return Time.unscaledTime - lastDialogueEndTime >= dialogueCooldown;
    }

    public void StartDialogue(DialogueSO dialogueSO)
    {
        currentDialogue = dialogueSO;
        dialogueIndex = 0;
        isDialogueActive = true;
        ShowDialogue();
    }

    public void AdvanceDialogue()
    {
        if (dialogueIndex < currentDialogue.lines.Length)
            ShowDialogue();
        else
            ShowChoices();
    }

    private void ShowDialogue()
    {
        DialogueLine line = currentDialogue.lines[dialogueIndex];

        GameManager.Instance.DialogueHistoryTracker.RecordNPC(line.speaker);

        portrait.sprite = line.speaker.portrait;
        actorName.text = line.speaker.actorName;
        dialogueText.text = line.text;

        canvasGroup.alpha = 1;
        canvasGroup.interactable = true;
        canvasGroup.blocksRaycasts = true;
        dialogueIndex++;
    }

    private void ShowChoices()
    {
        ClearChoices();
        if(currentDialogue.options.Length > 0)
        {
            for(int i = 0;i < currentDialogue.options.Length; i++)
            {
                var option = currentDialogue.options[i];

                choiceButton[i].GetComponentInChildren<TMP_Text>().text = option.optionName;
                choiceButton[i].gameObject.SetActive(true);

                choiceButton[i].onClick.AddListener(() => ChooseOption(option.nextDialogue));
            }
            EventSystem.current.SetSelectedGameObject(choiceButton[0].gameObject);
        }
        else
        {
            if(currentDialogue.turnInQuestOnEnd != null &&
                GameManager.Instance.QuestManager.IsQuestComplete(currentDialogue.turnInQuestOnEnd))
            {
                QuestEvent.OnQuestTurnInRequested?.Invoke(currentDialogue.turnInQuestOnEnd);
                EndDialogue();
            }

            else if(currentDialogue.offerQuestOnEnd != null)
            {
                EndDialogue();
                QuestEvent.OnQuestOfferRequested?.Invoke(currentDialogue.offerQuestOnEnd);
            }
            else
            {
                choiceButton[0].GetComponentInChildren<TMP_Text>().text = "结束";
                choiceButton[0].onClick.AddListener(EndDialogue);
                choiceButton[0].gameObject.SetActive(true);
                EventSystem.current.SetSelectedGameObject(choiceButton[0].gameObject);
            }
        }

    }

    private void ChooseOption(DialogueSO dialogueSO)
    {
        if (dialogueSO == null)
            EndDialogue();
        else
        {
            ClearChoices();
            StartDialogue(dialogueSO);
        }
    }

    private void EndDialogue()
    {
        dialogueIndex = 0;
        isDialogueActive = false;
        ClearChoices();

        canvasGroup.alpha = 0;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        lastDialogueEndTime = Time.unscaledTime;
    }

    private void ClearChoices()
    {
        foreach(var button in choiceButton)
        {
            button.gameObject.SetActive(false);
            button.onClick.RemoveAllListeners();
        }
    }
}
