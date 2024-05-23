using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FX_controller : MonoBehaviour      //감독에 들어있는 c#파일
{
    public GameObject FX_prefab;
    public GameObject EFT_prefab;
    public GameObject touch_pos;
    // Start is called before the first frame update
    void Start()
    { 
        //FX_summon(1, 1, 1,new Vector2(0,0));
    }

    public void FX_summon(int type, int color, int ex,Vector2 pos)   //ex 2=크기,방향 랜덤지정
    {    
        GameObject FX = Instantiate(FX_prefab);
        FX.GetComponent<FX_prefab_controller>().type = type;
        FX.transform.position = pos;
        switch (ex)
        {           
            case 2:     //플레이어 주변에 랜덤한 번개 애니메이션
                FX.transform.localScale = new Vector2(Random.Range(0.3f, 1.5f), Random.Range(0.3f, 1.5f));
                FX.transform.localRotation = Quaternion.Euler(new Vector3(0, 0, Random.Range(0, 359)));
                break;         
        } 
    }
    
    public void EFT_summon(int type, int color, int ex, GameObject parents, Vector2 pos)//여기서 문제가 있는건 확실
    {
        GameObject EFT = Instantiate(EFT_prefab);
        //EFT.GetComponent<FX_prefab_controller>().type = type;
        EFT.GetComponent<EFT_controller>().type = type;
        //EFT.transform.parent = parents.transform; 
        EFT.transform.position = pos;
        //Debug.Log("1");
        switch (ex)
        {
            case 2://플레이어 차징 이벤트
                touch_trigger.player_EFT[0] = EFT;
                EFT.transform.parent = parents.transform;
                break;
		}
    } 
}
