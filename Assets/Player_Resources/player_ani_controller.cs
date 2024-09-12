using System.Collections;
using System.Collections.Generic;
//여기에 대체 왜 유니티 드로잉 엔진이 자동생성 돼서 괴롭히냐고
using UnityEngine;

public class player_ani_controller : MonoBehaviour
{
    Animator animator;
    public GameObject Light;
    SpriteRenderer Light_Color;
    public GameObject Light_FX;
    ParticleSystem Light_FX_ParticleSystem;

	int Delay;
    int number;

    public GameObject Player_Bullet;
     
    GameObject Target_Prefab;
    Vector2 Target_Prefab_Pos;

    CircleCollider2D Player_Collider;

	private Vector3 PreviousPosition;//한 프레임 이전의 위치
	public float MoveSpeed;
    public float PreviousSpeed;

    public float ChangeSpeed;
	// Start is called before the first frame update
	void Start()
    {
        number = 0;
        Delay = 10;
        Light_Color = Light.GetComponent<SpriteRenderer>();
        animator = GetComponent<Animator>();
		PreviousPosition = gameObject.transform.position;
		PreviousSpeed = MoveSpeed;

		Light_FX_ParticleSystem = Light_FX.GetComponent<ParticleSystem>();
		//Player_Collider = this.GetComponent<CircleCollider2D>();
	}

    // Update is called once per frame
    void FixedUpdate()
    {
		MoveSpeed = Vector2.Distance(PreviousPosition, transform.position);
		//Debug.Log(MoveSpeed);
		
		switch (player_contraller.MovingMan)
        {
            case 0:
            case 3:

				ChangeSpeed = Mathf.Clamp((MoveSpeed - PreviousSpeed)*2, -0.1f, 0.8f);
				this.transform.localScale += new Vector3(ChangeSpeed, 0);
				this.transform.localScale += new Vector3((1 - this.transform.localScale.x) / 15, 0);

				break;
			case 1:
            case 2:

				ChangeSpeed = Mathf.Clamp((MoveSpeed - PreviousSpeed)*10, -0.2f, 0.4f);
				this.transform.localScale += new Vector3(ChangeSpeed, 0);
				this.transform.localScale += new Vector3((1 - this.transform.localScale.x) / 4, 0);

				break;
		}		      

		PreviousPosition = gameObject.transform.position;
        PreviousSpeed = MoveSpeed;

		Light_Color.color = new Color(this.GetComponent<SpriteRenderer>().color.r, this.GetComponent<SpriteRenderer>().color.b, this.GetComponent<SpriteRenderer>().color.g,0.3f);
        var mainModule = Light_FX_ParticleSystem.main;
        if(player_contraller.MovingMan == 3)//피격시
        {
            mainModule.startLifetime = 5;
        }else{

            mainModule.startLifetime = 0.8f;
        }

		mainModule.startColor = this.GetComponent<SpriteRenderer>().color;


		if (Delay == 0)
        {
            FindClosestPrefab("Enemy");
            if (Target_Prefab != null)
            {
                Vector2 dir = new Vector2(Target_Prefab_Pos.x - this.transform.position.x, Target_Prefab_Pos.y - this.transform.position.y);//플레이어와의 거리 x/y
                float Rv = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + 90;

                GameObject Bullet = Instantiate(Player_Bullet, this.transform.position, Quaternion.AngleAxis(Rv, Vector3.forward));
                Bullet.GetComponent<Player_Bullet_Controller>().speed = 0.15f;
                Bullet.GetComponent<Player_Bullet_Controller>().Bullet_Damage = 5;
                Bullet.transform.localScale = new Vector3(0.1f, 0.1f, 1);

                number++;
            }
            Delay = 8;
			if (number == 2)
            {
                number = 0;
                Delay = 80;
            }
        }
        else 
        {
            Delay--;
		}
    }

   
    public void InvincibilityTime_end()
    {
        if (player_contraller.MovingMan != 1)
        {
            player_contraller.invincibility = false;
        }
        animator.SetInteger("Type_Int",0);
    }

    //이 밑에 함수 애니메이션 파라미터에 꼬라박은거임 효율 겁나 떨어지니까 나중에 바꿔라
    public void Clear()
    {
        GetComponent<TrailRenderer>().startColor = Color.clear;
    }
    public void able()
    {
        GetComponent<TrailRenderer>().startColor = new Color(197f / 255f, 227f / 255f, 234f / 255f, 255);  
    }

    public void FindClosestPrefab(string Tag)//가장가까운 프리팹 옵젝과 위치를 가져오는 함수
    {
        GameObject[] prefabs = GameObject.FindGameObjectsWithTag(Tag);

        if (prefabs.Length == 0)
        {
            //Debug.LogWarning("No prefabs found with tag: " + Tag);
            return;
        }

        Transform closestPrefab = null;
        float closestDistance = float.MaxValue;

        foreach (GameObject prefab in prefabs)
        {
            float distance = Vector3.Distance(transform.position, prefab.transform.position);

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestPrefab = prefab.transform;

                Target_Prefab = prefab;
                Target_Prefab_Pos = prefab.transform.position;
            }
        }
    }
}
