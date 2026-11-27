using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 흐르는 우주 배경. 별을 풀에서 꺼내 뿌리고, 모든 별을 한 번의 FixedUpdate에서 움직인다.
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

    readonly List<BackgroundStar> stars = new List<BackgroundStar>(256);
    Transform cameraTf;
    int spawnTimer;

    void Awake()
    {
        cameraTf = Camera.main.transform;
    }

    void Start()
    {
        spawnTimer = 0;
        for (int i = 0; i < InitialCount; i++)
        {
            Produce(SpawnArea.Everywhere);
        }
        Pool.Prewarm(starPrefab, SpareCount);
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
                star.Release();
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

        BackgroundStar star = Pool.Spawn(starPrefab, position, rotation);
        star.Init(sprites);
        stars.Add(star);
    }
}
