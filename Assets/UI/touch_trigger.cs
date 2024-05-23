using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class touch_trigger : MonoBehaviour
{
    float Charging_float;
    public Slider Charging_Gauge;
    GameObject dir;
    public GameObject player;
    int Delay;
    public static GameObject[] player_EFT = new GameObject[10];//0= 기 모으는 이펙 1= 추후 추가
    RectTransform rectTransform;

    // Start is called before the first frame update
    void Start()
    {
        rectTransform = this.GetComponent<RectTransform>();
        Charging_float = 0;
        dir = GameObject.FindGameObjectWithTag("Dir");
        Delay = 0;
    }

    // Update is called once per frame
    void FixedUpdate()
    {        
        if (player_contraller.move_type == 3) 
        {
            this.rectTransform.anchoredPosition = new Vector3(player_contraller.point.x, player_contraller.point.y, 0);
            if (Input.GetMouseButton(0))
            {
                if (Charging_float < 1)
                {
                    if (Charging_float == 0)
                    {
                        dir.GetComponent<FX_controller>().EFT_summon(0, 1, 2, player, player.transform.position);
                    }
                    Charging_float += 0.015f;
                }
                else
                {
                    Charging_float = 1;
                    if(Delay == 0)
                    {
                        dir.GetComponent<FX_controller>().FX_summon(2, 1, 1, this.transform.position);
                        Delay = 55;
                    }else
                    {
                        Delay--;
					}
                }
            }else
            {
                if (Charging_float < 1)
                {
                    Destroy(player_EFT[0]);
                    player_contraller.MovingMan = 0;
                    player_contraller.move_type = 0;
                    //dir.GetComponent<FX_controller>().FX_summon(1, 2, 1, 1, this.transform.position);
                    Charging_float = 0;
                }
                else
                {
                    Destroy(player_EFT[0]);                                     
                    player_contraller.MovingMan = 1;
                    player_contraller.move_type = 0;
                    Charging_float = 0;
                    player_contraller.Delay = 0;

                    //Debug.Log("작동");
                    dir.GetComponent<FX_controller>().FX_summon(7, 1, 1,player.transform.position);
                    //dir.GetComponent<FX_controller>().FX_summon(6, 1, 1, player.transform.position);
                    dir.GetComponent<FX_controller>().FX_summon(5, 1, 1, player.transform.position);
                }  
                Delay = 0;
            }           
        }
        Charging_Gauge.value = Charging_float;
    }
}
