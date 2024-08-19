using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class summon_controller : MonoBehaviour
{
    public GameObject virus;
    public int Delay;
    public int Delay_Standard;

    public GameObject Mv_FX;

    // Start is called before the first frame update
    void Start()
    {
        Delay_Standard = 300;
        Delay = Delay_Standard;
        for (int i = 0; i < 5; i++)
        {
            Enemy_summon(0, 0);
        }
    }

    // Update is called once per frame
    void FixedUpdate()
    {                               
        if (Delay == 0)
        {
            Enemy_summon(0, 0);
            if (Delay_Standard != 30)
            {
                Delay_Standard -= 10;
            }
            Delay = Delay_Standard;
        }
        else
        {
            Delay--;
        }
    }

    public void Enemy_summon(int type_one,int type_two)
    {
        GameObject FX = Instantiate(virus);       
    }   
}
