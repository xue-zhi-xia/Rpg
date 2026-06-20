using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player_Bow : MonoBehaviour
{
    public Transform launchPoint;
    public GameObject arrowPrefab;
    public Vector2 aimDirection = Vector2.right;
    public PlayerMoveMent playerMoveMent;

    public float shootCooldown = .5f;
    private float shootTimer;

    public Animator anim;

    // Update is called once per frame
    void Update()
    {
        HandleAiming();
        shootTimer -= Time.deltaTime;

        if (Input.GetButtonDown("Shoot") && shootTimer <= 0)
        {
            playerMoveMent.isShooting = true;
            anim.SetBool("isShooting", true);

            
        }
        
    }

    private void OnEnable()
    {
        transform.localScale = new Vector3(1.2f, 1.2f,1);
        anim.SetLayerWeight(0, 0);
        anim.SetLayerWeight(1, 1);
    }

    private void OnDisable()
    {
        transform.localScale = new Vector3(1, 1, 1);
        anim.SetLayerWeight(0, 1);
        anim.SetLayerWeight(1, 0);
    }

    private void HandleAiming()
    {
        float horizontal = Input.GetAxisRaw("Horizontal");   // 检测玩家的水平输入
        float vertical = Input.GetAxisRaw("Vertical");       // 检测玩家的垂直输入
        if(horizontal != 0 || vertical != 0)
        {
            aimDirection = new Vector2(horizontal, vertical).normalized;
            anim.SetFloat("aimX", aimDirection.x);
            anim.SetFloat("aimY", aimDirection.y);
        }
    }

    public void Shoot()
    {
        if(shootTimer <= 0)
        {
            Arrow arrow = Instantiate(arrowPrefab, launchPoint.position, Quaternion.identity).GetComponent<Arrow>();
            arrow.direction = aimDirection;
            shootTimer = shootCooldown;
        }
        
        anim.SetBool("isShooting", false);
        playerMoveMent.isShooting = false;
    }
}
