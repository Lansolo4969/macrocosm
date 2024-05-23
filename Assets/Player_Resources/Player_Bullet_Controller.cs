using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Player_Bullet_Controller : MonoBehaviour
{
    GameObject player;
    public GameObject Damage_Collider;
    Vector3 Direction;
    public int Bullet_Damage;
    public float speed;

    GameObject dir;
    //Animator animator;

    // Start is called before the first frame update
    void Start()
    {
        //animator = GetComponent<Animator>();

        dir = GameObject.FindGameObjectWithTag("Dir");

        player = GameObject.FindWithTag("Player");
        //Direction  = new Vector2(player.transform.position.x - this.transform.position.x, player.transform.position.y - this.transform.position.y);
        this.GetComponent<TrailRenderer>().startWidth = this.transform.localScale.x * 0.85f;
        Direction = new Vector3(0, -1 * speed, 0); 

        GameObject collision = Instantiate(Damage_Collider, transform);
        collision.transform.position = transform.position;
        collision.transform.localScale = collision.transform.localScale * 0.85f;
        collision.GetComponent<Collision_Decision_Controller>().type = 1;
        collision.GetComponent<Collision_Decision_Controller>().Damage = Bullet_Damage;
        collision.GetComponent<Collision_Decision_Controller>().parents = this.gameObject;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        transform.Translate(Direction);
        if (Mathf.Abs(transform.position.x) > 4 || Mathf.Abs(transform.position.y) > 7)
            Destroy(gameObject);      
    }

    public void Collision()
    {
        Direction = new Vector3(0, 0, 0);
        dir.GetComponent<FX_controller>().EFT_summon(2, 1, 1, this.gameObject, this.transform.position);
        Destroy(gameObject);
    }
}
