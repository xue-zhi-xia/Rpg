using System.Collections;
using UnityEngine;

public class PlayerMoveMent : MonoBehaviour
{
    public int facingDirection = 1;
    public Rigidbody2D rb;
    public Animator anim;

    private bool isKnockedBack;
    public bool isShooting;

    //private bool isKnockedBack;
    public Player_Combat player_Combat;

    private void Update()
    {
        if (Input.GetButtonDown("Slash") && player_Combat.enabled == true)
        {
            if(player_Combat == null)
            {
                player_Combat = GetComponent<Player_Combat>();
            }
            player_Combat.Attack();
        }
    }
    // 每秒50帧
    void FixedUpdate()
    {
        if (isShooting)
        {
            rb.velocity = Vector2.zero;
        }
        else if(isKnockedBack == false)
        {
            //检查水平方向的值
            float horizontal = Input.GetAxis("Horizontal");
            //检查垂直方向的值
            float vertical = Input.GetAxis("Vertical");
            if (horizontal > 0 && transform.localScale.x < 0 ||
               horizontal < 0 && transform.localScale.x > 0)
            {
                Flip();
            }
            anim.SetFloat("horizontal", Mathf.Abs(horizontal));
            anim.SetFloat("vertical", Mathf.Abs(vertical));
            rb.velocity = new Vector2(horizontal, vertical) * StatsManager.Instance.speed;
        }
        
    }
    void Flip()
    {
        facingDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }
    public void Knockback(Transform enemy,float force,float stuntime) 
    {
        isKnockedBack = true;
        Vector2 direction = (transform.position - enemy.position).normalized;
        rb.velocity = direction * StatsManager.Instance.knockbackForce;
        StartCoroutine(KnockbackCounter(StatsManager.Instance.knockbackTime));
    }
    IEnumerator KnockbackCounter(float stuntime)
    {
        yield return new WaitForSeconds(stuntime);
        rb.velocity = Vector2.zero;
        isKnockedBack = false;

    }
}
