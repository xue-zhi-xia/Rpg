using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Elevation_entry : MonoBehaviour
{
    //高山脉碰撞体
    public Collider2D[] mountainColliders;
    //边界山脉碰撞体
    public Collider2D[] boundaryColliders;
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.tag == "Player")
        {
            foreach (Collider2D mountain in mountainColliders)
            {
                mountain.enabled = false;
            }
            foreach (Collider2D boundary in boundaryColliders)
            {
                boundary.enabled = true;
            }
            collision.gameObject.GetComponent<SpriteRenderer>().sortingOrder = 15;
        }
        
    }
}
