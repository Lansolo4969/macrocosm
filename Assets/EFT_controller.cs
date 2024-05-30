using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EFT_controller : MonoBehaviour
{
    ParticleSystem ps;
    public int type;

    public GameObject EFT_1;
    public GameObject EFT_1_1;
    public GameObject EFT_2;
    public GameObject EFT_3;

    int Delay;
    // Start is called before the first frame update
    void Start()
    {
		ps = GetComponent<ParticleSystem>();
        switch(type)
        {
            case 0:
                EFT_1.SetActive(true);
                EFT_1_1.SetActive(true);
                break;

            case 1:
                EFT_2.SetActive(true);
                Delay = 50;
                break;
            case 2:
                EFT_3.SetActive(true);//여기에 무언가 문제가 있다				
				Delay = 30;
                break;
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        switch (type)
        {
            case 1:
            case 2:
                if (Delay == 0)
                {
                    Destroy(gameObject);
                }
                else
                {
                    Delay--;
                }
                break;
        }
    }
    
}
