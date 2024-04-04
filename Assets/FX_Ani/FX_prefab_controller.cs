using System.Collections;
using System.Collections.Generic;
using UnityEngine;
 
public class FX_prefab_controller : MonoBehaviour
{
    public Animator FX_ani;  
    public int type;
    GameObject player;
    public GameObject ani;
    SpriteRenderer sr;
    public int ani_type;

    void Start()
    {
        sr = ani.GetComponent<SpriteRenderer>();
        switch (type) 
        {
            case 1:
                FX_ani.SetInteger("Type_Int", Random.Range(1,4));
                break;
            case 2:
                FX_ani.SetInteger("Type_Int", 4);                
                break;
            case 5:
            case 6:
            case 7:
                FX_ani.SetInteger("Type_Int", type);
                Vector2 dir_1 = new Vector2(player_contraller.point.x - this.transform.position.x, player_contraller.point.y - this.transform.position.y);
                float angle_1 = Mathf.Atan2(dir_1.y, dir_1.x) * Mathf.Rad2Deg;
                //this.transform.Translate(Vector3.forward);
                //this.transform.localScale -= new Vector3(0.7f, 0.7f, 0.0f);//이자식 발동 안됨
                transform.rotation = Quaternion.AngleAxis(angle_1 - 90, Vector3.forward);                 
                break;
            case 8:
                player = GameObject.FindWithTag("Player");
                FX_ani.SetInteger("Type_Int", 6);
                Vector2 dir_2 = new Vector2(player.transform.position.x - this.transform.position.x, player.transform.position.y - this.transform.position.y);
                FX_ani.speed = 1.7f; 
                this.transform.localScale = new Vector3(1f, 1.4f, 0.0f);
                float angle_2 = Mathf.Atan2(dir_2.y, dir_2.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.AngleAxis(angle_2 - 90, Vector3.forward);
                //this.transform.Translate(Vector3.forward);
                sr.material.color = new Color(255 / 255f,177 / 255f, 244 / 255f);
                break;
            case 9:
                this.transform.localScale = new Vector3(6f, 6f, 0);
                FX_ani.SetInteger("Type_Int", 8);
                break;
            case 10://얘는 ex가 5 이상일떄 걍 ani_type대로 애니메이션 재생시키는거임
                FX_ani.SetInteger("Type_Int", ani_type);                              
                break;
        }
    }

	void FixedUpdate()
	{
        if (type == 2) 
        {
            this.transform.position = new Vector3(player_contraller.point.x, player_contraller.point.y, 0);
        }
    }

	public void End()
    {
        Destroy(this.gameObject);
    }
}
