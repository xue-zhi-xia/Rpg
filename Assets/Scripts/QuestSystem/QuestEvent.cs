using System;
using UnityEngine;

public static class QuestEvent
{
    public static Action<QuestSO> OnQuestOfferRequested;
    public static Action<QuestSO> OnQuestTurnInRequested;
    public static Action<QuestSO> OnQuestAccepted;

    public static Func<QuestSO, bool> IsQuestComplete;
}
