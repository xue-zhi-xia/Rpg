using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class PlayerHealth : MonoBehaviour
{

    public TMP_Text healthText;
    public Animator HealthTextAnim;
    public void Start()
    {
        healthText.text = $"HP:{StatsManager.Instance.currentHealth}/{StatsManager.Instance.maxHealth}";
    }
    public void ChangeHealth(int amount)
    {
        StatsManager.Instance.currentHealth += amount;
        HealthTextAnim.Play("Health_updata");
        healthText.text = $"HP:{StatsManager.Instance.currentHealth}/{StatsManager.Instance.maxHealth}";
        if (StatsManager.Instance.currentHealth <= 0)
        {
            //使玩家直接消失
            gameObject.SetActive(false);
        }
    }
}
