using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class background : MonoBehaviour
{
    string folderName = "bg_image"; // 리소스 폴더내의 폴더 이름
    public Sprite[] imageArray;

    public int typeImage;  
    public GameObject parents;
    public float Distance;
    public SpriteRenderer img;//얘 이미지 정의

    // Start is called before the first frame update
    void Start()
    {

        img = GetComponent<SpriteRenderer>();
        //Debug.Log(typeImage);        
        object[] loadedImages = Resources.LoadAll(folderName, typeof(Sprite));

        // object 배열을 Sprite 배열로 캐스팅
        imageArray = new Sprite[loadedImages.Length];
        for (int i = 0; i < loadedImages.Length; i++)
        {
            imageArray[i] = (Sprite)loadedImages[i];
        }
        

        Distance = Random.Range(1.0f, 5.0f);//클수록 멀리있음
        if(Random.Range(0, 9) == 1)
        {
            typeImage = Random.Range(0, 3);
        }
        else
        {
            typeImage = Random.Range(3, 10);
        }

        img.sprite = imageArray[typeImage];

        if (typeImage < 2)//성운 타입: 컬러 알파값 조정 및 높은 스케일
        {
            transform.localScale = new Vector3(Distance * 3f, Distance * 3f, 1);
            img.color = new Color(Random.Range(0.7f,1f), Random.Range(0.7f, 1f), Random.Range(0.7f, 1f), Random.Range(0, 0.1f));
        }
        else if (typeImage > 6)//별들:알파값 대신 밝기조절 상대적으로 중간 스케일
        {
            transform.localScale = new Vector3(3 / Distance, 3 / Distance, 1);
            img.color = new Color(Random.Range(0.7f, 1f), Random.Range(0.7f, 1f), Random.Range(0.7f, 1f), Random.Range(0.05f, 0.4f));
        }
        else //별:알파값 대신 밝기조절 상대적으로 낮은 스케일
        {
            transform.localScale = new Vector3(0.5f / Distance, 0.5f / Distance, 1);
            img.color = new Color(Random.Range(0.7f, 1f), Random.Range(0.7f, 1f), Random.Range(0.7f, 1f), 1);
        }
    } 

    // Update is called once per frame
    void FixedUpdate()
    {
        //transform.Translate(0, -parents.GetComponent<background_dir>().Y_speed, 0);
        transform.position = new Vector3(transform.position.x, transform.position.y - (parents.GetComponent<background_dir>().Yspeed / (Distance*3)), 3 - Distance); 
        if(transform.position.y <= Camera.main.transform.position.y - 14)
        {
            Destroy(this.gameObject);
		}
    }
}
