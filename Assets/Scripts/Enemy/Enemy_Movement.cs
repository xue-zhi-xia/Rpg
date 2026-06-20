using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_Movement : MonoBehaviour
{
    public float speed;
    private Rigidbody2D rb;
    private EnemyState enemystate; 
    private Transform player;
    private int faceDirection = -1;
    private Animator anim;
    public float attackRange = 2;
    public float attackCooldown = 2;
    private float attackCooldownTimer;
    public float PlayerDetectRange = 5;
    public Transform detectionPoint;
    public LayerMask playerLayer;
    
    // Start is called before the first frame update
    void Start()
    {
        
        rb = GetComponent<Rigidbody2D> ();
        anim = GetComponent<Animator>();
        ChangeState(EnemyState.Idle);
    }

    // Update is called once per frame
    void Update()
    {
        if(enemystate != EnemyState.Knockback)
        {
            CheckForPlayer();
            if (attackCooldownTimer > 0)
            {
                attackCooldownTimer -= Time.deltaTime;
            }

            if (enemystate == EnemyState.Chasing)
            {
                Chase();
            }
            else if (enemystate == EnemyState.Attacking)
            {
                rb.velocity = Vector2.zero;
            }
        }
        

    }
    void Chase()
    {
         
        if (player.position.x > transform.position.x && faceDirection == -1 ||
               player.position.x < transform.position.x && faceDirection == 1)
        {
            Filp();
        }
        Vector2 direction = (player.position - transform.position).normalized;
        rb.velocity = direction * speed;
    }
    void Filp()
    {
        faceDirection *= -1;
        transform.localScale = new Vector3(transform.localScale.x * -1, transform.localScale.y, transform.localScale.z);
    }
    private void CheckForPlayer()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(detectionPoint.position,PlayerDetectRange,playerLayer);
        if(hits.Length > 0)
        {
            player = hits[0].transform;
            if (Vector2.Distance(transform.position, player.position) <= attackRange && attackCooldownTimer <= 0)
            {
                attackCooldownTimer = attackCooldown;
                ChangeState(EnemyState.Attacking);
            }
            else if(Vector2.Distance(transform.position,player.position) > attackRange && enemystate != EnemyState.Attacking)
            {
                ChangeState(EnemyState.Chasing);
            }

        }
        else
        {
            rb.velocity = Vector2.zero;
            ChangeState(EnemyState.Idle);
        }
        
    }
    
    public void ChangeState(EnemyState newState)
    {
        //退出当前状态
        if(enemystate == EnemyState.Idle)
        {
            anim.SetBool("isIDLE", false);
        }
        else if (enemystate == EnemyState.Chasing)
        {
            anim.SetBool("isMoving", false);
        }
        else if(enemystate == EnemyState.Attacking)
        {
            anim.SetBool("isAttacking", false);
        }
        //改变状态
        enemystate = newState;
        //加载新状态
        if (enemystate == EnemyState.Idle)
        {
            anim.SetBool("isIDLE", true);
        }
        else if(enemystate == EnemyState.Chasing)
        {
            anim.SetBool("isMoving", true);
        }
        else if(enemystate == EnemyState.Attacking)
        {
            anim.SetBool("isAttacking", true);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(detectionPoint.position, PlayerDetectRange);
    }
}
public enum EnemyState
{
    Idle,
    Chasing,
    Attacking,
    Knockback,
}
