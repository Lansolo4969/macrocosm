using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class touch_trigger : MonoBehaviour
{
    float Charging_float;
    public Slider Charging_Gauge;
    public GameObject dir;
    public GameObject Start_EFT;
    public GameObject player;
    public GameObject Title;
    public GameObject UI_HP;
    int Delay;
    public static GameObject[] player_EFT = new GameObject[10];//0= 기 모으는 이펙 1= 추후 추가

    RectTransform rectTransform;
    RectTransform rectTransform_UI_HP;

    int Start_Delay;
    int Start_hmm;
    Vector2 point;
    GameObject EFT;
    public static int st;

    public background_dir background_dir;

    // Start is called before the first frame update
    void Start()
    {
        rectTransform_UI_HP = UI_HP.GetComponent<RectTransform>();
        rectTransform = this.GetComponent<RectTransform>();
        Charging_float = 0;
        Delay = 0;
        Start_Delay = 0;
        st = 0;


		dir.SetActive(true);//*****************************************시작 애니메이션 스킵!!!
		player.GetComponent<player_contraller>().enabled = true;
		st = 2;
	}

    // Update is called once per frame
    void FixedUpdate()
    {
        point = Camera.main.ScreenToWorldPoint(new Vector2(Input.mousePosition.x, Input.mousePosition.y));
        if (st==0)
        {
            if (Input.GetMouseButton(0))
            {
                if (Vector2.Distance(point, player.transform.position) > 1f && Start_Delay == 0)
                {
                    Start_Delay = -1;
                }
                if (Vector2.Distance(point, player.transform.position) <= 1f && Start_Delay >= 0)
                {
                    Start_Delay = 1;
                }

            }
            if (!Input.GetMouseButton(0))
            {
                if (Start_Delay == 1)
                {
                    Start_hmm = 1;
                    Debug.Log("start");
                    st = 1;
                    EFT = Instantiate(Start_EFT);
                    EFT.transform.position = player.transform.position;
                }
                Start_Delay = 0;
            }
            if (Start_Delay == 1)
            {
               // Debug.Log("으");
            }
        }else if(st == 1)
        {
            if (Start_Delay == 102)
            {
                player.transform.position = new Vector2(0, -11);
                player.SetActive(false);
            }
            if (Start_Delay < 102)
            {
                //rectTransform_UI_HP.anchoredPosition += new Vector2(((-6) - rectTransform_UI_HP.anchoredPosition.x) /1000, 0);일단 포기
                Title.transform.Translate(-0.001f * Start_Delay, 0,0);
            }
            else if (Start_Delay > 101 && Start_Delay < 400)
            {
                Camera.main.transform.Translate(0, 0.01f * Start_hmm, 0);
                for (int i = 0; i < Start_hmm/30; i ++) 
                {
                    background_dir.produce(0);
                }
                if (Start_Delay < 350)
                {
                    Start_hmm++;
                }else
                {
                    Start_hmm -= 5;
                }
            }
            else if(Start_Delay == 400)
            {
                //Camera.main.transform.position = new Vector3(0, 0, -10);
                player.SetActive(true);
                Start_hmm = 50;
		    }
            else if (Start_Delay > 400 && Start_Delay < 450)
            {
                Start_hmm--;
                player.transform.Translate(0, 0.007f * Start_hmm, 0);
            }else if(Start_Delay == 450)
            {
                dir.SetActive(true);
                player.GetComponent<player_contraller>().enabled = true;
                st = 2;//시작.
            }

            if (Start_Delay == 249)
            {
                Destroy(EFT);
                Camera.main.transform.position = new Vector3(0, -261.75f, -10);
                int i = 0;
                while (i < 90)
                {
                    background_dir.produce(1);
                    i++;
                }
            }


            Start_Delay++;
        }else if(st == 2)
        {
            st = 3;
		}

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
                    //dir.GetComponent<FX_controller>().FX_summon(7, 1, 1,player.transform.position);
                    //dir.GetComponent<FX_controller>().FX_summon(5, 1, 1, player.transform.position);
                }  
                Delay = 0;
            }           
        }
        Charging_Gauge.value = Charging_float;
    }
}
