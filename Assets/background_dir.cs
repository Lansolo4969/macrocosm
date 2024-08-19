using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class background_dir : MonoBehaviour
{
    public GameObject BackGroundPrefab;
    public float Yspeed;
    int RandomTime;
    // Start is called before the first frame update
    void Start()
    {
        Yspeed = 0.05f;
        RandomTime = 0;
        background_play();

        //Debug.Log("dkkkkk");
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if(RandomTime == 0)
        {
            for (int t = 0; t <= Random.Range(0, 2); t++)
            {
                produce(0);               
            }
            RandomTime = Random.Range(20,60);
        }
        RandomTime--;
    }

    public void produce(int type) 
    {
        Quaternion R_rotation = Quaternion.Euler(0, 0, Random.Range(0, 360));
        switch (type)
        {
            case 0://위쪽에서 천천히 소환                
                GameObject p = Instantiate(BackGroundPrefab, new Vector3(Random.Range(-3.2f, 3.2f), Camera.main.transform.position.y + Random.Range(13f, 16f), 0), R_rotation, this.gameObject.transform);
                //p.GetComponent<background>().Distance = Random.Range(1.0f, 3.0f);
                //p.GetComponent<background>().typeImage = Random.Range(0, 7);
                p.GetComponent<background>().parents = this.gameObject;
                break;

            case 1://전체에 배경 이미지 뿌리기
                GameObject q = Instantiate(BackGroundPrefab, new Vector3(Random.Range(-3.2f, 3.2f), Camera.main.transform.position.y + Random.Range(-11f, 13f), 0), R_rotation, this.gameObject.transform);
                //p.GetComponent<background>().Distance = Random.Range(1.0f, 3.0f);
                //p.GetComponent<background>().typeImage = Random.Range(0, 7);
                q.GetComponent<background>().parents = this.gameObject; 
                break;
        }      
    }
 
    public void background_play()
    {
        int i = 0;
        while (i < 120) 
        {
            produce(1);
            i++;
        }
	}
}
       