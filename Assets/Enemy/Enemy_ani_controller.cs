using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_ani_controller : MonoBehaviour
{
    public GameObject virus;
    public GameObject Enemy_Bullet;
    public GameObject Movement_FX;
    public Animator animator;
	public Material White_Material;
    Material Usually_Material;
	GameObject dir;

    int move_type;
    int Deley;

    //Vector2 Demage_pos_saved;
    //Vector2 My_OriginalVector;

    Vector2 Mv;
    // Start is called before the first frame update
    void Start()
    {
        Deley = 0;
        move_type = 0;
        animator = GetComponent<Animator>();
        dir = GameObject.FindGameObjectWithTag("Dir");
        Usually_Material = this.GetComponent<SpriteRenderer>().material;

	}

    // Update is called once per frame
    void FixedUpdate()
    {
        if (Deley == 0)
        {
            move_type = 0;
        }
        else
        {
            switch (move_type)
            {
                case 1:
                    virus.transform.position -= new Vector3(Mv.x, Mv.y, 0);
                    break;
            }
            //최대 최소 범위가 +범위에만 있음 그래서 -이동을 못함 내일 버그 해결해
            if (Deley == 3)
            {
                this.GetComponent<SpriteRenderer>().material = Usually_Material;
            }
            Deley--;
        }
    }

    private void OnTriggerEnter2D(Collider2D OtherCollision)
    {
        if (OtherCollision.gameObject.tag == "Collision")
        {
            Collision_Decision_Controller collision_script = OtherCollision.GetComponent<Collision_Decision_Controller>();
            if (collision_script.parents.tag == "Player" && collision_script.type == 2)
            {
                Take_Enemy_Damage(collision_script.Damage, 1, OtherCollision.gameObject.transform.position);
			}              
        }
        if(OtherCollision.gameObject.tag == "Player_ani")
        {
            Take_Enemy_Damage(10, 1, OtherCollision.gameObject.transform.position);
            dir.GetComponent<Player_UI_controller>().Takes_Player_Damage(5, 0, this.transform.position);
        }
    }

    public void Take_Enemy_Damage(int Demage_Level, int Demage_Type, Vector3 Demage_pos)
    {
        if (virus.GetComponent<Enemy_controller>().Enemy_HP <= 0)
        {
            virus.GetComponent<Enemy_controller>().death(0);
        }        
        //Demage_pos_saved = Demage_pos;
        Vector2 My_OriginalVector = transform.position;
        virus.GetComponent<Enemy_controller>().Enemy_HP -= Demage_Level;
        Deley = 10;
        this.GetComponent<SpriteRenderer>().material = White_Material;//피격시 오브젝트를 하양게 물들임

		switch (Demage_Type) 
        {       
            case 0:
				FX_summon(0, new Color(204f / 255f, 110f / 255f, 204f / 255f), 6, Demage_pos, this.transform.position);//보랏빛
				FX_summon(0, Color.red, 4, Demage_pos, this.transform.position);//빨강
				break;
			case 1:
				FX_summon(0, new Color(204f / 255f, 110f / 255f, 204f / 255f), 10, Demage_pos, this.transform.position);
				FX_summon(0, Color.red, 10, Demage_pos, this.transform.position);
				move_type = 1;
            Mv = new Vector2(Mathf.Sign(Demage_pos.x - My_OriginalVector.x) * 0.05f / (Mathf.Clamp((Mathf.Abs(Demage_pos.x - My_OriginalVector.x)), 0.4f, 2f)),
            Mathf.Sign(Demage_pos.y - My_OriginalVector.y) * 0.05f / (Mathf.Clamp((Mathf.Abs(Demage_pos.y - My_OriginalVector.y)), 0.4f, 2f)));
                break;
        }
    }

	public void FX_summon(int type, Color FXcolor, int repetition, Vector2 FX_Demage_pos, Vector2 pos)
	{
        for (int i = 0; i < repetition; i++)
        {
            GameObject FX = Instantiate(Movement_FX);

			FX.transform.position = pos;

			MovementFXcontroller sp = FX.GetComponent<MovementFXcontroller>();
			sp.type = type;
			sp.Demage_pos = FX_Demage_pos;
            sp.color_type = FXcolor;
		}
        
	}

	public void Attack_one_1()//바라보는 방향으로 중간크기 탄환 한개 발사
    {
        GameObject Bullet = Instantiate (Enemy_Bullet, virus.transform.position, virus.transform.rotation);
        Bullet.GetComponent<Enemy_Bullet_controller>().speed = 0.08f;
        Bullet.GetComponent<Enemy_Bullet_controller>().Bullet_Damage = 3;
        dir.GetComponent<FX_controller>().FX_summon(8, 0, 3, virus.transform.position);
    }

    public void Attack_one_2()//바라보는 방향으로 작은크기 탄환 세갈래로 발사
    {
        for (int i = -1;i < 2;i++) 
        {
            Quaternion endRotation = Quaternion.Euler(0f, 0f, virus.transform.eulerAngles.z + (50 * i));
            GameObject Bullet = Instantiate(Enemy_Bullet, transform.position, endRotation);
            Bullet.transform.localScale = new Vector3(0.5f, 0.5f, 1);
            Bullet.GetComponent<Enemy_Bullet_controller>().speed = 0.04f;
            Bullet.GetComponent<Enemy_Bullet_controller>().Bullet_Damage = 2;
        }      
    }

    public void ward()//행동 멈추고 각도 원래대로 고정
    {
        virus.GetComponent<Enemy_controller>().pattern_int = -999;
        //virus.transform.rotation = Quaternion.Euler(0,0,0);
        virus.GetComponent<Enemy_controller>().Rv = 0;
    }

    public void Ani_End()
    {
        animator.SetInteger("Pattern", 0);
        virus.GetComponent<Enemy_controller>().Rv = 0;
        virus.GetComponent<Enemy_controller>().delay = 0;
    }
}
