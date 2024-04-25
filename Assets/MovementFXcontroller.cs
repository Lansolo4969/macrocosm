using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MovementFXcontroller : MonoBehaviour
{
    public int typeImage;
    //public GameObject parents;
    public Vector2 Distance;
    public int type;
    int Delay;
    public Vector2 Demage_pos;
	// Start is called before the first frame update
	void Start()
    {
        Delay = 30;
        //Debug.Log(typeImage);
        transform.localScale = new Vector3(0.1f , 0.1f, 1);
        Distance = new Vector2(Demage_pos.x - this.transform.position.x + Random.Range(-0.1f,0.1f), Demage_pos.y - this.transform.position.y + Random.Range(-0.1f, 0.1f));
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
            this.transform.Translate(-(Distance.x/80) * Delay, -(Distance.y / 80) * Delay,0);
        }
    }
}
