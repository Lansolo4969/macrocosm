using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EFT_controller : MonoBehaviour
{
    ParticleSystem ps;
    public int type;

    public GameObject EFT_Charging;
    public GameObject EFT_Charging_start;
    public GameObject EFT_TouchAction_2;
    public GameObject EFT_Bullet_End;
    int Delay;

    // Start is called before the first frame update
    void Start()
    {
		ps = GetComponent<ParticleSystem>();
        switch(type)
        {
            case 0:
				EFT_Charging.SetActive(true);
				EFT_Charging_start.SetActive(true);
                Delay = 256256;
                break;
            case 1:
				EFT_TouchAction_2.SetActive(true);
                Delay = 50;
                break;
            case 2:
				EFT_Bullet_End.SetActive(true);//여기에 무언가 문제가 있다 
                Delay = 30;				
                break;
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {
		switch (type)
		{
			case 0:
				transform.rotation = Quaternion.identity;
				break;			
		}

		if (Delay == 0)
        {
            Destroy(gameObject);
		}else
        {
            Delay--;
		}
    }
    
}
