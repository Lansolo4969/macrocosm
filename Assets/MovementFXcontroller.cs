using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MovementFXcontroller : MonoBehaviour
{
    public int typeImage;
    public GameObject parents;
    public Vector2 Distance;
    int Delay;
    // Start is called before the first frame update
    void Start()
    {
        Delay = 10;
        //Debug.Log(typeImage);
        transform.localScale = new Vector3(1 , 1, 1);
        Distance = new Vector2(parents.transform.position.x - this.transform.position.x, parents.transform.position.y - this.transform.position.y);
	}
    
    // Update is called once per frame                                                                                                                 
    void FixedUpdate()
    { 
        if(Delay == 0) 
        {
            Destroy(gameObject);
        }else
        {
            Delay--;
            this.transform.Translate((Distance.x/100) * Delay, (Distance.y / 100) * Delay,0);
        }
    }
}
