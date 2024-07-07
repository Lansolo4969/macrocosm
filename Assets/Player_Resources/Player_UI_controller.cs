using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Player_UI_controller : MonoBehaviour
{
    public static int Player_HP;
    public GameObject Damage_UI_FX;
    int FixedUpdate_type;
    int Delay;
    public GameObject Player;
    public GameObject HP_UI;
    Vector2 point;
    //public GameObject Player;
    // Start is called before the first frame update
    void Start()
    {
        Player_HP = 20;
        FixedUpdate_type = 0;
        HP_UI.GetComponent<Slider>().maxValue = Player_HP;
        HP_UI.GetComponent<Slider>().value = Player_HP;

        float aspectRatio = Camera.main.orthographicSize * 2 * ((float)Screen.width / Screen.height);
        Debug.Log(Camera.main.orthographicSize * 2 * ((float)Screen.width / Screen.height));
        //HP_UI.GetComponent<RectTransform>().anchoredPosition = new Vector2(5.619296f - aspectRatio - 193.8556f,-387.548f);
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (!Input.GetMouseButton(0))
        {
            if (Vector2.Distance(point, Player.transform.position) < 1f)
            {
                Debug.Log("ssssssssssssssssssssssssssssssssssssssssssssst");
            }
        }
        point = Camera.main.ScreenToWorldPoint(new Vector2(Input.mousePosition.x, Input.mousePosition.y));
		if (Input.GetMouseButton(0))
		{
			if (Vector2.Distance(point,Player.transform.position)<1f)
            {
				Debug.Log("asdf");
			}           
        }
		
		switch (FixedUpdate_type)
        {
            case 1:
                Damage_UI_FX.GetComponent<SpriteRenderer>().color = new Color(1, 1, 1, (((float)Delay * 6f) / 255f));
                if (Delay > 19)
                {
                    float Random_X = Random.Range(-0.1f, 0.1f);
                    //float Random_Y = Random.Range(0f, 0.2f);

                    Camera.main.transform.position = new Vector3(Random_X, 0, -10);                    
                }                
                else if(Delay == 0)
                {
                    Time.timeScale = 1f;
                    FixedUpdate_type = 0;
                    if(player_contraller.MovingMan == 3)
                    {
                        player_contraller.MovingMan = 0;
					}
                    Camera.main.transform.position = new Vector3(0, 0, -10);
                    break;
                }               
                Delay--;
                break;  
        }    
    }

    public void Takes_Player_Damage(int Demage_Level, int Demage_Type, Vector3 Demage_pos)
    {
        if (player_contraller.invincibility == false)
        {
            Player.GetComponent<player_contraller>().player_type_void(1,Demage_pos);
            Time.timeScale = 0.5f;
            FixedUpdate_type = 1;
            Delay = 25;
            Player_HP -= Demage_Level;
            HP_UI.GetComponent<Slider>().value = Player_HP;
        }
    }
}
