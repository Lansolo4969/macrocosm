using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MovementFXcontroller : MonoBehaviour
{
    public int typeImage;
    public GameObject parents;
    public float Distance;
    // Start is called before the first frame update
    void Start()
    {
        //Debug.Log(typeImage);
        transform.localScale = new Vector3(1 , 1, 1);
    }

    // Update is called once per frame                                                                                                                 
    void FixedUpdate()
    { 
        //transform.Translate(0, -parents.GetComponent<background_dir>().Y_speed, 0);
        transform.position = new Vector3(transform.position.x, transform.position.y - (parents.GetComponent<background_dir>().Yspeed / (Distance * 2)), 3 - Distance);
        if (transform.position.y <= -6)
        {
            Destroy(this.gameObject);
        }
    }
}
