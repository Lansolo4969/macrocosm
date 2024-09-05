using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.UI.Image;

public class player_contraller : MonoBehaviour
{
    public static bool invincibility;//무적 여부
    public static Vector3 point;
    public static int move_type;
    public static int Delay;
    public static int MovingMan;

    public GameObject player_ani;
    public GameObject GiveDamage_Collider;    

    float MouseToPlayerDistance;
    float Tv;
    int speed;
    Vector3 OriginalVector;
    Vector3 OriginalTargetVector;
    float OriginalDistance;
	GameObject dir;

    Vector3 Bullet_Transform_saved;
    Vector2 dtn;

	// Start is called before the first frame update
	void Start()
    {
        invincibility = false;
        MovingMan = 0;
        speed = 6;
        move_type = 0;
        Delay = 0;
        dir = GameObject.FindGameObjectWithTag("Dir");
    }

    // Update is called once per frame
    void FixedUpdate()
    {
		//gameObject.GetComponent<CircleCollider2D>().enabled = !invincibility;
		point = Camera.main.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, 0));
        MouseToPlayerDistance = Vector2.Distance(point, this.gameObject.transform.position);
		dtn = new Vector2(point.x - this.transform.position.x, point.y - this.transform.position.y);
		//Debug.Log(point.x - this.transform.position.x);
		//Debug.Log(point.y - this.transform.position.y);
		if (MovingMan == 0)
        {
			transform.rotation = Quaternion.AngleAxis(Mathf.Atan2(dtn.y, dtn.x) * Mathf.Rad2Deg, Vector3.forward);
			if (Input.GetMouseButton(0))//클릭 시=====================================================================================================================================
            {
                if (move_type == 0)
                {
                    if (MouseToPlayerDistance < 0.8)//플레이어 근처
                    {						
						this.transform.Translate(MouseToPlayerDistance/speed, 0, 0);
						//this.transform.Translate((point.x - this.transform.position.x) / speed, (point.y - this.transform.position.y) / speed, 0);
                        move_type = 1;
                    }
                    else//플레이어와 멀리 있
                    {
                        Delay = 0;
                        move_type = 500;//홀드/클릭 인식
                    }
                }
                else if (move_type == 1)
                {
					this.transform.Translate(MouseToPlayerDistance / speed, 0, 0);
					//this.transform.Translate((point.x - this.transform.position.x) / speed, (point.y - this.transform.position.y) / speed, 0);
                }
                else if (move_type == 3)//홀드 인식 완
                {
                    if (Delay == 14)
                    {
                        dir.GetComponent<FX_controller>().FX_summon(1, 1, 2, new Vector2(transform.position.x + Random.Range(-0.6f, 0.6f), transform.position.y + Random.Range(-0.6f, 0.6f)));                       
                        Delay = 0;
                    }
                    Delay++;
                }
                else if (move_type == 500)//인식 모드
                {
                    Delay++;
                }
                if (Delay == 8 && move_type == 500)
                {
                    //Debug.Log("홀드");//8프레임 이상
                    OriginalVector = this.transform.position;
                    Delay = 13;
                    move_type = 3;
                }
            }
            else//클릭 종료시==========================================================================================================================================================
            {
                if (move_type == 500)
                {
                    //Debug.Log("클릭");//8프레임 이하
                    OriginalVector = this.transform.position;
                    Delay = 0;
                    MovingMan = 2;
                }              
                else
                {
                    move_type = 0;
                }
                move_type = 0;
            }

            if (player_ani.GetComponent<TrailRenderer>().time > 0)
            {
                player_ani.GetComponent<TrailRenderer>().time -= 0.008f;
            } else if (player_ani.GetComponent<TrailRenderer>().enabled == true) 
            {
                //Debug.Log("1");
                invincibility = false;
                player_ani.GetComponent<TrailRenderer>().time = 0;
                player_ani.GetComponent<TrailRenderer>().enabled = false;
            }           
        }
        else if(MovingMan == 1)//차지대쉬
        {
            if (Delay == 0)
            {
                invincibility = true;
                OriginalTargetVector = point;
                player_ani.GetComponent<TrailRenderer>().enabled = true;
                player_ani.GetComponent<TrailRenderer>().time = 0.5f;

				dir.GetComponent<FX_controller>().FX_summon(7, 1, 1, this.transform.position);
				dir.GetComponent<FX_controller>().FX_summon(5, 1, 1, this.transform.position);
			}

            if(Delay == 15)
            {
                //dir.GetComponent<FX_controller>().FX_summon(9, 1, 9, this.transform.position);
               

                GameObject collision = Instantiate(GiveDamage_Collider);
                collision.transform.position = transform.position;
                collision.transform.localScale = new Vector3(1.5f,1,0);
                collision.GetComponent<Collision_Decision_Controller>().type = 2;
                collision.GetComponent<Collision_Decision_Controller>().Damage = 15;
                collision.GetComponent<Collision_Decision_Controller>().parents = this.gameObject;

                dir.GetComponent<FX_controller>().EFT_summon(1, 1, 1, gameObject, transform.position);

                MovingMan = 0;    
                move_type = 0;
            }
            else
            {
                Delay++;
                OriginalDistance = Vector2.Distance(OriginalTargetVector,OriginalVector);                
				this.transform.Translate((OriginalDistance/120)*Delay,0 ,0);
				//1부터 15까지 더한값 = 120이므로 딜레이 값대로 더하면 값은 같아진다.                
			}
		}
		else if(MovingMan == 2)//일반대쉬
        {			
			if (Delay == 0)
			{
				invincibility = true;
				OriginalTargetVector = point;
				player_ani.GetComponent<TrailRenderer>().enabled = true;
				player_ani.GetComponent<TrailRenderer>().time = 0.5f;

				dir.GetComponent<FX_controller>().FX_summon(7, 1, 1, this.transform.position);
				dir.GetComponent<FX_controller>().FX_summon(5, 1, 1, this.transform.position);
			}

			if (Delay == 8)
			{
                //dir.GetComponent<FX_controller>().FX_summon(9, 1, 9, this.transform.position);

                /*
				GameObject collision = Instantiate(Damage_Collider);
				collision.transform.position = transform.position;
				collision.transform.localScale = new Vector3(1.5f, 1, 0);
				collision.GetComponent<Collision_Decision_Controller>().type = 2;
				collision.GetComponent<Collision_Decision_Controller>().Damage = 15;
				collision.GetComponent<Collision_Decision_Controller>().parents = this.gameObject;

				//dir.GetComponent<FX_controller>().EFT_summon(1, 1, 1, gameObject, transform.position);
                */

				MovingMan = 0;
				move_type = 0;
			}
			else
			{
				Delay++;
				OriginalDistance = Vector2.Distance(OriginalTargetVector, OriginalVector);
				this.transform.Translate((OriginalDistance / 36) * Delay, 0, 0);
				//1부터 8까지 더한값 = 36이므로 딜레이 값대로 더하면 값은 같아진다.                
			}
		}
        else if(MovingMan == 3)//탄환에 피격후 밀려나는 상태
        {
            transform.Translate(new Vector3(-((Bullet_Transform_saved.x - OriginalVector.x) / 15), -((Bullet_Transform_saved.y - OriginalVector.y) / 15), 0), Space.World);
        }
        //Debug.Log(MovingMan);       
    } 
    
    public void player_type_void(int type,Vector3 Bullet_Transform)
    {
        switch(type)
        {
            case 0://기본상태 전환
                MovingMan = 0;
                break;
            case 1://특정 탄환에 피격 시
                if (move_type == 3)
                {
                    player_contraller.invincibility = true;
                    
                    player_ani.GetComponent<Animator>().SetInteger("Type_Int", 1);
                }
                else
                {                   
                    player_contraller.invincibility = true;
                    Bullet_Transform_saved = Bullet_Transform;
                    OriginalVector = transform.position;
                    MovingMan = 3;
                   
                    player_ani.GetComponent<Animator>().SetInteger("Type_Int", 1);
                }
                break;
        }
	}
}   