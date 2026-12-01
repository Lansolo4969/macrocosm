using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 흐르는 우주 배경. 별은 이 오브젝트의 자식으로 두고 풀에서 재사용하며,
/// 모든 별을 한 번의 FixedUpdate에서 움직인다. (게임에서 풀링을 쓰는 곳은 여기뿐이다.)
/// </summary>
public class BackgroundDirector : MonoBehaviour
{
    public enum SpawnArea
    {
        Above = 0,       // 화면 위쪽 바깥에서 천천히 내려온다
        Everywhere = 1,  // 화면 전체에 뿌린다
    }

    const int InitialCount = 120;
    const int SpareCount = 40;   // 흐르는 동안 쓸 여분
    const float ScrollSpeed = 0.05f;
    const float SpawnRangeX = 3.2f;
    const float DespawnBelowCamera = 14f;

    [SerializeField] BackgroundStar starPrefab;
    [Tooltip("0~1: 성운, 2~9: 별 (이름순)")]
    [SerializeField] Sprite[] sprites;

    readonly List<BackgroundStar> stars = new List<BackgroundStar>(256);   // 화면에 나와 있는 별
    readonly Stack<BackgroundStar> pool = new Stack<BackgroundStar>(64);   // 꺼 둔 채 대기 중인 별
    Transform tf;
    Transform cameraTf;
    int spawnTimer;

    void Awake()
    {
        tf = transform;
        cameraTf = Camera.main.transform;
    }

    void Start()
    {
        spawnTimer = 0;
        for (int i = 0; i < InitialCount; i++)
        {
            Produce(SpawnArea.Everywhere);
        }

        // 플레이 도중 끊기지 않도록 여분을 미리 만들어 둔다
        for (int i = 0; i < SpareCount; i++)
        {
            BackgroundStar star = Instantiate(starPrefab, tf);
            star.gameObject.SetActive(false);
            pool.Push(star);
        }
    }

    void FixedUpdate()
    {
        if (spawnTimer == 0)
        {
            // 1~2개: 조건의 난수는 반복마다 다시 뽑는다(원래 동작 그대로)
            for (int t = 0; t <= Random.Range(0, 2); t++)
            {
                Produce(SpawnArea.Above);
            }
            spawnTimer = Random.Range(20, 60);
        }
        spawnTimer--;

        // 멀리 있는 별일수록 느리게 흐른다
        float despawnY = cameraTf.position.y - DespawnBelowCamera;
        for (int i = stars.Count - 1; i >= 0; i--)
        {
            BackgroundStar star = stars[i];
            Vector3 position = star.tf.position;
            position.y -= ScrollSpeed / (star.distance * 3f);
            position.z = 3f - star.distance;
            star.tf.position = position;

            if (position.y <= despawnY)
            {
                int last = stars.Count - 1;
                stars[i] = stars[last];
                stars.RemoveAt(last);

                star.gameObject.SetActive(false);
                pool.Push(star);
            }
        }
    }

    public void Produce(SpawnArea area)
    {
        float cameraY = cameraTf.position.y;
        float y = area == SpawnArea.Above
            ? cameraY + Random.Range(13f, 16f)
            : cameraY + Random.Range(-11f, 13f);

        Vector3 position = new Vector3(Random.Range(-SpawnRangeX, SpawnRangeX), y, 0f);
        Quaternion rotation = Quaternion.Euler(0f, 0f, Random.Range(0, 360));

        BackgroundStar star;
        if (pool.Count > 0)
        {
            star = pool.Pop();
            star.tf.SetPositionAndRotation(position, rotation);
            star.gameObject.SetActive(true);
        }
        else
        {
            star = Instantiate(starPrefab, position, rotation, tf);
        }

        star.Init(sprites); // 종류/크기/색을 매번 새로 정하므로 이전 모습이 남지 않는다
        stars.Add(star);
    }
}
