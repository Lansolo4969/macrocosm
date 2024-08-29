using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Collision_Decision_Controller : MonoBehaviour
{
    GameObject Dir;
    public int type;
    public int Damage;
    public GameObject parents;
    public GameObject FX;
    // Start is called before the first frame update
    void Start()
    {
        Dir = GameObject.FindGameObjectWithTag("Dir");
    }

    // Update is called once per frame 
    void FixedUpdate()
    {
        switch (type)
        {
            case 2://광역공격 (맞는쪽에서 충돌판정 진행
                Destroy(gameObject);  
                break;
        }
    }

    private void OnTriggerEnter2D(Collider2D OtherCollision)
    {
        switch (type)
        {
            case 1:
                //Debug.Log(parents.name);
                if (parents.name == "Enemy_Bullet(Clone)")
                {
                    if (OtherCollision.gameObject.tag == "Player_ani")
                    {
                        gameObject.GetComponent<CircleCollider2D>().enabled = false;//이 오브젝트의 충돌판정 삭제
                        Dir.GetComponent<Player_UI_controller>().Takes_Player_Damage(Damage, 0, transform.position);//Damage만큼 체력피해
                        parents.GetComponent<Enemy_Bullet_controller>().Collision();//총알 파괴
                    }
                }
                else if (parents.name == "Player_Bullet(Clone)") 
                {
                    if (OtherCollision.gameObject.tag == "Enemy")
                    {
                        gameObject.GetComponent<CircleCollider2D>().enabled = false;
                        OtherCollision.gameObject.GetComponent<Enemy_ani_controller>().Take_Enemy_Damage(Damage, 0, gameObject.transform.position);
                        parents.GetComponent<Player_Bullet_Controller>().Collision();
                    }
                }
                break;
        }
    }
}
