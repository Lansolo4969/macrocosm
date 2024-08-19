using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_controller : MonoBehaviour
{
    public Animator animator;
    GameObject player;
    GameObject[] closestPrefabs = new GameObject[10];

    public int degree;
    Vector3 TargetPos;
    Vector3 ThisPos;

    Vector3 TargetDistance;
    public int pattern_int;
    int speed;
    public int delay;
    public int delay_two;//그냥 만능변수로 사용할꺼임
    public int Enemy_HP;
    //int delay_two;

    float magnification;
    float Mv;

    float total;

    int Yv_standard;
    int Yv;
    public int Yv_magnification;
    int Yv_speed;

    public float Rv;

    int Ran_dom;
    //private Vector3[] previousPositions = new Vector3[50];
    //private List<Transform> closestPrefabs = new List<Transform>();
    // Start is called before the first frame update
    void Start()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        //speed = Random.Range(40,100);//높을 수록 느려짐(반비례함)
        //speed = 400;
        Yv_speed = 800;
        Rv = 0;
        degree = 1;//임시
        this.transform.position = new Vector3(Random.Range(-2.5f,2.5f), 6.5f, 0);
        delay = 0;
        //delay_two = 0;
        Yv_standard = 30;//임시
        Yv_magnification = 1;

        Enemy_HP = 40;
        pattern(-1);
    }

    // Update is called once per frame
    void FixedUpdate()
    { 
        ThisPos = this.transform.position;      
        if (delay == 0)
        {
            //Ran_dom = Random.Range(6, 21);//실험용
            Ran_dom = Random.Range(1, 21);           
            if (Ran_dom < 4) 
            {
                pattern(1);
            }else if(Ran_dom > 3 && Ran_dom < 6)
            {
                pattern(2);
            }else if(Ran_dom == 20)
            {
                delay = 1;//인식을 위해 1로 늘림
                pattern(3);//콤보타임!
            }else
            {
                pattern(0);
            }
        }
        else
        {
            switch(pattern_int)
            {
                case -1:
                case 0:

                    Mv += magnification;
                    this.transform.Translate((TargetDistance.x / total) * (float)Mv, (TargetDistance.y / total) * (float)Mv, 0);

                    if (Mv == speed / 2)
                    {
                        magnification *= -1;
                    }                   

                    break;

                case 1://공격시 플레이어 바라볼때
                case 2:

                    Vector2 dir = new Vector2(player.transform.position.x - this.transform.position.x, player.transform.position.y - this.transform.position.y);//플레이어와의 거리 x/y
                    Rv = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90;

                    break;
                case 3://콤보 받은 애들이 부모 위치로 이동뒤 멈추기
                    Mv += magnification;
                    this.transform.Translate((TargetDistance.x / total) * (float)Mv, (TargetDistance.y / total) * (float)Mv, 0);

                    if (Mv == speed / 2)
                    {
                        magnification *= -1;
                    }
                    if(delay == 1)
                    {
                        delay = 99999;
                        pattern_int = -100;
					}
                    break;
                case 4://콤보 주체가 이동(돌격)
                    if (delay < speed - 1)
                    {
                        Mv += magnification;
                        this.transform.Translate((TargetDistance.x / total) * (float)Mv, (TargetDistance.y / total) * (float)Mv, 0);

                        if (Mv == speed / 2)
                        {
                            magnification *= -1;
                        }

                        for (int i = 0; i < 4; i++)//콤보 당한 애들 이동시킴
                        {
                            //Debug.Log(closestPrefabs[0]);
                            if(closestPrefabs[i] != null)
                            { 
                                Vector2 PrefabsPos = closestPrefabs[i].transform.position;
                                closestPrefabs[i].transform.Translate((this.transform.position.x - PrefabsPos.x)/(7 * (i+1)), (this.transform.position.y - PrefabsPos.y) / (7 * (i + 1)), 0);//찾은녀석들한테 콤보 발동
                            }
                        }

                    }
                    if(delay == 1)
                    {
                        delay_two--;
                        if(delay_two == 0)//8번 반복 뒤 끝내기
                        {
                            delay = 0;
                            for (int i = 0; i < 4; i++)
                            {
                                if (closestPrefabs[i] != null)
                                {
                                    closestPrefabs[i].GetComponent<Enemy_controller>().delay = 0;
                                    closestPrefabs[i].GetComponent<Enemy_controller>().Yv_magnification = 1;
                                }
                            }
                            return;
                        }
                        speed = Random.Range(30, 61);
                        while (speed % 2 != 0)
                        {
                            speed = Random.Range(30, 61);
                        }

                        ThisPos = this.transform.position;
                        TargetPos = new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(-3.7f, 0.5f), 0);
                        TargetDistance = new Vector3((TargetPos.x - ThisPos.x), (TargetPos.y - ThisPos.y), 0);                      
                        delay = speed - 1;
                        magnification = 1;
                        Mv = 0;

                        total = ((speed / 2) * (1 + (speed / 2))) - (speed / 2);                      
                    }
                    break;

            }            
            delay--;            
        }

        transform.rotation = Quaternion.AngleAxis(Rv, Vector3.forward);

        Yv += Yv_magnification;
        if(Yv == Yv_standard || Yv == -Yv_standard)
        {
            Yv_magnification *= -1;
		}
        transform.Translate(0, ((float)Yv) / ((float)Yv_speed), 0);
        //Debug.Log(Yv);
    }

    public void pattern(int type)
    {
        switch(type)
        {
            case -1:
                speed = Random.Range(60, 111);
                while (speed % 2 != 0)//speed를 40과 70 사이의 짝수로 정의
                {
                    speed = Random.Range(60, 111);
                }

                ThisPos = this.transform.position;
                TargetPos = new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(2f, 3.7f), 0);
                TargetDistance = new Vector3((TargetPos.x - ThisPos.x), (TargetPos.y - ThisPos.y), 0);
                delay = speed - 1;
                magnification = 1;
                Mv = 0;

                total = ((speed / 2) * (1 + (speed / 2))) - (speed / 2);

                Yv_standard = 30;
                Yv_speed = 800;

                break;

            case 0:
                speed = Random.Range(60, 111);
                while (speed % 2 != 0)//speed를 40과 70 사이의 짝수로 정의
                {
                    speed = Random.Range(60, 111);
                }

                ThisPos = this.transform.position;
                TargetPos = new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(-1f, 3.7f), 0);
                TargetDistance = new Vector3((TargetPos.x - ThisPos.x), (TargetPos.y - ThisPos.y), 0);
                delay = speed - 1;
                magnification = 1;
                Mv = 0;

                total = ((speed / 2) * (1 + (speed / 2))) - (speed / 2);

                Yv_standard = 30;
                Yv_speed = 800;
                
                break;

            case 1:
                //TargetDistance = this.transform.position;               
                delay = 99999;

                Yv = 0;
                Yv_standard = 20;
                Yv_speed = 1800;             

                animator.SetInteger("Pattern", 1);

                break;
            case 2:
                //TargetDistance = this.transform.position;               
                delay = 99999;

                Yv = 0;
                Yv_standard = 20;
                Yv_speed = 1800;

                animator.SetInteger("Pattern", 2);

                break;
            case 3:
                pattern_int = 3;
                FindClosestPrefabs("Enemy",4);
                
                if (closestPrefabs[3] == null)
                {
                    pattern_int = -100; 
                    return;//불만족시 리턴
				}
                //Debug.Log("콤보타임!");//조건 만족시
                for (int i = 0; i < 4;i++)
                {
                    closestPrefabs[i].GetComponent<Enemy_controller>().Combo(0,this.gameObject);//찾은녀석들한테 콤보 발동
                    //closestPrefabs[i].transform.localScale = new Vector3(0.5f,0.5f,1);//임시                    
                }

                //일단 하지마
                type = 4;
                speed = Random.Range(30, 61);
                while (speed % 2 != 0)
                {
                    speed = Random.Range(30, 61);
                }

                ThisPos = this.transform.position;
                TargetPos = new Vector3(Random.Range(-2.7f, 2.7f), Random.Range(-3.7f, 0.5f), 0);
                TargetDistance = new Vector3((TargetPos.x - ThisPos.x), (TargetPos.y - ThisPos.y), 0);
                delay = speed - 1 + 120;//콤보 받은 애들이 본인에게 올때까지 기다리기
                magnification = 1;
                Mv = 0;

                total = ((speed / 2) * (1 + (speed / 2))) - (speed / 2);

                Yv_standard = 40;
                Yv_speed = 1000;

                delay_two = 9;

                break;           
        }
        pattern_int = type;
    } 

    void FindClosestPrefabs(string targetTag, int numberOfPrefabsToFind)
    {
        for (int i = 0; i < closestPrefabs.Length; i++)
        {
            closestPrefabs[i] = null;
        }      
     
        GameObject[] prefabs = GameObject.FindGameObjectsWithTag(targetTag);//해당 태그의 모든 프리팹 가져오고

        if (prefabs.Length < numberOfPrefabsToFind)//근데 목표 개수보다 적으면 리턴
        {
            //Debug.LogWarning("없");
            return;
        }

        Transform currentTransform = transform;// 현 옵젝의 트랜스폼

        // 프리팹을 거리순으로 정렬함
        System.Array.Sort(prefabs, (prefab1, prefab2) =>
            Vector3.Distance(currentTransform.position, prefab1.transform.position)
            .CompareTo(Vector3.Distance(currentTransform.position, prefab2.transform.position)));

        int count = numberOfPrefabsToFind;
        // 가장 가까운 프리팹부터 배열에 추가
        for (int i = 0; i < prefabs.Length; i++)//배열 길이만큼 반복, 긴것부터 시작.
        {
            Enemy_controller Script = prefabs[i].transform.parent.GetComponent<Enemy_controller>();
            if (Script.degree == 1 && Script.pattern_int == 0) 
            {
                closestPrefabs[numberOfPrefabsToFind - count] = prefabs[i].transform.parent.gameObject;//여기에 조건 만족한 프리팹들 저장
                //Debug.Log(prefabs[i].transform.parent);
                count--;
                if(count == 0)
                {
                    break;
				}
            }
        }
    }

    public void Combo(int type,GameObject Parent)
    {        
        Mv = 0;
        Yv = 0;
        Yv_magnification = 0;//왕잠시 멈춤 무조건 초기화해!! 꼭!!       

        speed = Random.Range(50, 111);
        while (speed % 2 != 0)//speed를 40과 70 사이의 짝수로 정의
        {
            speed = Random.Range(50, 111);
        }
        //speed = 10;//임시

        ThisPos = this.transform.position;
        TargetPos = Parent.transform.position;
        TargetDistance = new Vector3((TargetPos.x - ThisPos.x), (TargetPos.y - ThisPos.y), 0);
        delay = speed - 1;
        magnification = 1;
        Mv = 0;

        total = ((speed / 2) * (1 + (speed / 2))) - (speed / 2);
        pattern_int = 3;
    }

    public void death(int type)
    {
        switch (type)
        {
            case 0://기본적인 죽음(플레이어에게 맞아죽음)
            if(pattern_int == 4)//콤보 주체로써 활동했으면
            {
                for (int i = 0; i < 4; i++)//다른 애들 콤보에서 해방
                {
                    if (closestPrefabs[i] != null)
                    {
                        closestPrefabs[i].GetComponent<Enemy_controller>().delay = 0;
                        closestPrefabs[i].GetComponent<Enemy_controller>().Yv_magnification = 1;
                    }        
                }     
            }
            Player_UI_controller.score += 100;
            Destroy(gameObject);
                break;
        }
    }
}
