using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FX_prefab_Ani_controller : MonoBehaviour
{
    public GameObject FX_entity;
    // Start is called before the first frame update
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void End()
    {
        Destroy(FX_entity);
        //Destroy(this.gameObject);
    }
}
