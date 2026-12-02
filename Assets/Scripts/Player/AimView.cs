using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 조준 중의 화면 표시. PlayerController가 조준하는 동안 화면 프레임마다 Show를 부른다.
/// 조준하는 동안 플레이어 몸에서 액체가 뻗어 나온다(LiquidBlobs 셰이더: 가까운 방울끼리 녹아 붙는다).
/// - 몸에서 뱉을 방향으로 뻗어 나간 화살 모양의 덩어리
/// - 손가락 쪽으로 당겨진, 삼킨 것들을 감싼 방울과 몸을 잇는 끈
/// - 둘레를 입체적으로 도는 물방울들: 많이 당길수록 넓게 퍼지고 빨리 돈다
/// </summary>
public class AimView : MonoBehaviour
{
    const int MaxBlobs = 64;                 // 셰이더의 MAX_BLOBS와 같아야 한다

    // 몸을 감싸는 막: 기본 모습(지름 0.5)보다 살짝 커서, 몸 스프라이트가 액체 속의 핵처럼 보인다
    const float BodyRadius = 0.3f;
    const float BodyPulse = 0.02f;           // 숨 쉬듯 부풀었다 줄어드는 폭
    const float BodyPulseSpeed = 0.22f;      // 프레임당 위상 변화(라디안)

    // 화살: 몸에서 뻗어 나간 목과 그 끝의 촉. 길이는 몸 중심에서 촉 중심까지다.
    const float ArrowMinLength = 0.5f;
    const float ArrowMaxLength = 1.0f;
    const int NeckBlobs = 6;
    const float NeckBaseRadius = 0.09f;      // 몸에 붙은 쪽 굵기
    const float NeckTipRadius = 0.035f;      // 촉에 붙은 쪽 굵기
    const float NeckWave = 0.03f;            // 목이 좌우로 출렁이는 폭
    const float NeckWaveSpeed = 0.3f;
    const float BulgeRadius = 0.025f;        // 몸에서 촉으로 밀려가는 불룩한 마디
    const float BulgeSpeed = 0.45f;
    const float HeadMinScale = 0.3f;
    const float HeadMaxScale = 0.5f;
    const int DripCount = 3;                 // 촉 끝에서 떨어져 나가는 방울
    const float DripTravel = 0.6f;
    const float DripRadius = 0.055f;
    const float DripSpeed = 0.035f;

    // 삼킨 것들을 감싼 방울과, 몸과 잇는 끈
    const float ClumpMinDistance = 0.8f;
    const float ClumpMaxDistance = 1.7f;
    const float ClumpSpinPerFrame = 3f;
    const float ClumpShake = 0.03f;          // 끝까지 당겼을 때 떨리는 폭
    const float ClumpSkin = 0.1f;            // 덩어리를 감싸는 액체의 두께
    const int StrandBlobs = 8;
    const float StrandEndRadius = 0.13f;
    const float StrandLooseRadius = 0.11f;   // 살짝 당겼을 때 끈 가운데의 굵기
    const float StrandTautRadius = 0.045f;   // 끝까지 당겼을 때: 가늘게 늘어난다

    // 둘레를 도는 물방울
    const int RingCount = 3;                 // 서로 다른 각도로 기운 궤도 수
    const int HeadsPerRing = 2;
    const int GhostsPerHead = 8;             // 머리 뒤로 남는 꼬리 방울 수
    const float RingSquash = 0.36f;          // 궤도를 눕혀 보이게 하는 납작함(1이면 정면에서 본 원)
    const float OrbitMinRadius = 0.6f;
    const float OrbitMaxRadius = 1.45f;
    const float OrbitMinSpeed = 5f;          // 프레임당 도는 각도
    const float OrbitMaxSpeed = 21f;
    const float GhostSpacing = 7f;           // 꼬리 방울 사이 각도
    const float PrecessPerFrame = 0.7f;      // 궤도 자체가 천천히 돌아가는 속도
    const float DepthScale = 0.35f;          // 앞쪽은 크게, 뒤쪽은 작게
    const float BackAlpha = 0.4f;            // 몸 뒤로 넘어간 쪽의 밝기
    const float OrbitHeadScale = 1.0f;
    const float OrbitTailScale = 0.8f;

    const float AppearPerFrame = 0.12f;      // 조준을 시작할 때 뻗어 나오는 속도
    const float RetractPerFrame = 0.25f;     // 조준이 끝났을 때 몸으로 빨려 들어가는 속도
    const float PowerEase = 0.08f;           // 당긴 세기를 따라가는 속도
    const float QuadMargin = 0.4f;

    static readonly int BlobsId = Shader.PropertyToID("_Blobs");
    static readonly int BlobCountId = Shader.PropertyToID("_BlobCount");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly Color ClumpTint = new Color(0.8f, 1f, 1f, 1f);

    [Tooltip("액체를 그리는 사각형. LiquidBlobs 머티리얼을 쓴다.")]
    [SerializeField] MeshRenderer liquid;
    [Tooltip("플레이어 몸. 액체가 이 색을 따라간다.")]
    [SerializeField] SpriteRenderer body;
    [Tooltip("화살촉에 맺히는 빛")]
    [SerializeField] SpriteRenderer headGlow;
    [SerializeField] Sprite dropSprite;
    [Tooltip("조준하는 동안 손가락 쪽으로 당겨지는 덩어리")]
    [SerializeField] MorselCluster clump;
    [Tooltip("플레이어 몸보다 앞에 그려지는 순서")]
    [SerializeField] int frontOrder = 7;
    [Tooltip("플레이어 몸보다 뒤에 그려지는 순서")]
    [SerializeField] int backOrder = 3;

    readonly Vector4[] blobs = new Vector4[MaxBlobs];
    int blobCount;
    Vector2 boundsMin;
    Vector2 boundsMax;

    Transform liquidTf;
    MaterialPropertyBlock block;
    SpriteRenderer[] orbit;      // [궤도][머리][꼬리] 순서로 펼친 배열. 꼬리 0번이 머리다.

    Transform follow;            // 조준이 끝난 뒤 액체가 빨려 들어갈 곳(플레이어)
    Vector2 direction;
    float appear;                // 0→1: 뻗어 나온 정도
    float shownPower;
    float clumpRadius;
    float phase;                 // 출렁임에 쓰는 프레임 수
    float orbitPhase;
    float precession;
    bool retracting;

    /// <summary>조준 표시가 떠 있는지.</summary>
    public bool Visible { get; private set; }
    /// <summary>당겨진 덩어리의 위치. 뱉을 때 여기서부터 날아간다.</summary>
    public Vector3 ClumpPosition => clump.transform.position;

    void Awake()
    {
        follow = transform.parent;
        liquidTf = liquid.transform;
        block = new MaterialPropertyBlock();

        // 방울 좌표는 월드 기준이라 사각형은 부모의 회전을 따라가면 안 된다
        var mesh = new Mesh { name = "LiquidQuad" };
        mesh.vertices = new[] { new Vector3(0f, 0f), new Vector3(1f, 0f), new Vector3(1f, 1f), new Vector3(0f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        liquid.GetComponent<MeshFilter>().sharedMesh = mesh;
        liquid.sortingOrder = backOrder + 1;
        liquid.enabled = false;

        orbit = new SpriteRenderer[RingCount * HeadsPerRing * (GhostsPerHead + 1)];
        for (int i = 0; i < orbit.Length; i++)
        {
            var go = new GameObject(i % (GhostsPerHead + 1) == 0 ? "OrbitDrop" : "OrbitTail", typeof(SpriteRenderer));
            go.transform.SetParent(transform, false);
            orbit[i] = go.GetComponent<SpriteRenderer>();
            orbit[i].sprite = dropSprite;
            orbit[i].enabled = false;
        }

        headGlow.enabled = false;
    }

    /// <summary>center에서 aimDirection으로 뱉으려는 조준을 한 프레임 그린다. power는 0~1의 당긴 세기.</summary>
    /// step은 지난 시간을 프레임 수로 센 값이다(슬로모션과 상관없이 실제 시간 기준, 1 = 1/50초).
    public void Show(Vector2 center, Vector2 aimDirection, float power, IReadOnlyList<Morsel> morsels, float step)
    {
        if (!Visible)
        {
            Visible = true;
            if (!retracting)
            {
                appear = 0f;
            }
            retracting = false;
            shownPower = power;

            liquid.enabled = true;
            headGlow.enabled = true;
            SetOrbitEnabled(true);
            clump.Show(morsels, ClumpTint);
            clumpRadius = clump.Radius;
        }

        direction = aimDirection;
        appear = Mathf.MoveTowards(appear, 1f, AppearPerFrame * step);
        shownPower = Mathf.MoveTowards(shownPower, power, PowerEase * step);
        phase += step;

        Color color = body.color;
        DrawLiquid(center, color, true);
        DrawClump(center, step);
        DrawOrbit(center, color, step);
    }

    /// <summary>조준을 끝낸다. 뻗어 있던 액체는 몇 프레임에 걸쳐 몸으로 빨려 들어간다.</summary>
    public void Hide()
    {
        if (!Visible) return;

        Visible = false;
        retracting = true;
        headGlow.enabled = false;
        SetOrbitEnabled(false);
        clump.Hide();
    }

    void FixedUpdate()
    {
        if (!retracting) return;

        appear -= RetractPerFrame;
        if (appear <= 0f)
        {
            appear = 0f;
            retracting = false;
            liquid.enabled = false;
            return;
        }

        phase += 1f;
        DrawLiquid(follow.position, body.color, false);
    }

    void SetOrbitEnabled(bool on)
    {
        for (int i = 0; i < orbit.Length; i++)
        {
            orbit[i].enabled = on;
        }
    }

    // ---- 액체 ----

    void AddBlob(Vector2 position, float radius)
    {
        if (blobCount == MaxBlobs || radius <= 0f) return;

        blobs[blobCount++] = new Vector4(position.x, position.y, radius, 0f);
        boundsMin = Vector2.Min(boundsMin, position - new Vector2(radius, radius));
        boundsMax = Vector2.Max(boundsMax, position + new Vector2(radius, radius));
    }

    // 몸, 화살, 끈, 삼킨 것들을 감싼 방울을 방울 목록으로 만들어 셰이더에 넘긴다.
    // withClump가 false면(조준이 끝나 빨려 들어가는 중) 화살만 남는다.
    void DrawLiquid(Vector2 center, Color color, bool withClump)
    {
        blobCount = 0;
        boundsMin = center;
        boundsMax = center;

        var side = new Vector2(-direction.y, direction.x);

        // 몸
        AddBlob(center, BodyRadius + Mathf.Sin(phase * BodyPulseSpeed) * BodyPulse);

        // 화살: 목 → 촉. 길이와 촉의 크기는 당긴 세기를 따른다.
        float length = Mathf.Lerp(ArrowMinLength, ArrowMaxLength, shownPower) * appear;
        float headScale = Mathf.Lerp(HeadMinScale, HeadMaxScale, shownPower) * Mathf.Clamp01(appear * 1.5f);
        Vector2 headCenter = center + direction * length;

        for (int i = 1; i <= NeckBlobs; i++)
        {
            float t = i / (NeckBlobs + 1f);
            // 양 끝은 고정되고 가운데가 출렁인다
            float sway = Mathf.Sin(t * 7f - phase * NeckWaveSpeed) * NeckWave * Mathf.Sin(t * Mathf.PI) * appear;
            // 몸에서 촉 쪽으로 불룩한 마디가 밀려간다
            float bulge = Mathf.Max(0f, Mathf.Sin(t * 9f - phase * BulgeSpeed)) * BulgeRadius;
            AddBlob(center + direction * (length * t) + side * sway, Mathf.Lerp(NeckBaseRadius, NeckTipRadius, t) + bulge);
        }

        // 촉: 가운데 덩어리, 앞으로 뾰족해지는 끝, 뒤로 젖혀진 양 날개
        AddBlob(headCenter, 0.17f * headScale);
        AddBlob(headCenter + direction * (0.13f * headScale), 0.12f * headScale);
        AddBlob(headCenter + direction * (0.25f * headScale), 0.075f * headScale);
        AddBlob(headCenter + direction * (0.34f * headScale), 0.035f * headScale);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 wing = side * sign;
            AddBlob(headCenter - direction * (0.07f * headScale) + wing * (0.17f * headScale), 0.105f * headScale);
            AddBlob(headCenter - direction * (0.17f * headScale) + wing * (0.30f * headScale), 0.065f * headScale);
            AddBlob(headCenter - direction * (0.26f * headScale) + wing * (0.40f * headScale), 0.03f * headScale);
        }

        // 촉 끝에서 떨어져 나가며 작아지는 방울
        Vector2 tip = headCenter + direction * (0.36f * headScale);
        for (int i = 0; i < DripCount; i++)
        {
            float life = Mathf.Repeat(phase * DripSpeed * (1f + shownPower) + i / (float)DripCount, 1f);
            AddBlob(tip + direction * (life * DripTravel * headScale), DripRadius * (1f - life) * headScale);
        }

        if (withClump)
        {
            // 삼킨 것들을 감싼 방울과, 당길수록 가늘게 늘어나는 끈
            float distance = Mathf.Lerp(ClumpMinDistance, ClumpMaxDistance, shownPower) * appear;
            Vector2 clumpCenter = center - direction * distance;
            float middle = Mathf.Lerp(StrandLooseRadius, StrandTautRadius, shownPower);

            for (int i = 1; i <= StrandBlobs; i++)
            {
                float t = i / (StrandBlobs + 1f);
                float sway = Mathf.Sin(t * 5f + phase * NeckWaveSpeed) * NeckWave * 0.6f * Mathf.Sin(t * Mathf.PI);
                AddBlob(clumpCenter + direction * (distance * (1f - t)) + side * sway, Mathf.Lerp(StrandEndRadius, middle, Mathf.Sin(t * Mathf.PI)));
            }
            AddBlob(clumpCenter, (clumpRadius + ClumpSkin) * Mathf.Clamp01(appear * 1.5f));

            headGlow.transform.position = headCenter;
            float glowScale = Mathf.Lerp(0.5f, 0.9f, shownPower) * appear;
            headGlow.transform.localScale = new Vector3(glowScale, glowScale, 1f);
            headGlow.color = new Color(color.r, color.g, color.b, Mathf.Lerp(0.25f, 0.6f, shownPower) * appear);
        }

        // 사각형은 방울이 있는 범위만 덮는다
        Vector2 min = boundsMin - new Vector2(QuadMargin, QuadMargin);
        Vector2 size = boundsMax - boundsMin + new Vector2(QuadMargin, QuadMargin) * 2f;
        liquidTf.SetPositionAndRotation(new Vector3(min.x, min.y, 0f), Quaternion.identity);
        Vector3 parentScale = liquidTf.parent.lossyScale;
        liquidTf.localScale = new Vector3(size.x / parentScale.x, size.y / parentScale.y, 1f);

        liquid.GetPropertyBlock(block);
        block.SetVectorArray(BlobsId, blobs);
        block.SetInt(BlobCountId, blobCount);
        block.SetColor(ColorId, color);
        liquid.SetPropertyBlock(block);
    }

    // 삼킨 것들의 덩어리: 뱉을 방향의 반대쪽(손가락 쪽)으로 당겨진다
    void DrawClump(Vector2 center, float step)
    {
        float distance = Mathf.Lerp(ClumpMinDistance, ClumpMaxDistance, shownPower) * appear;
        Vector2 shake = Random.insideUnitCircle * (ClumpShake * shownPower);

        Transform clumpTf = clump.transform;
        clumpTf.position = center - direction * distance + shake;
        clumpTf.Rotate(0f, 0f, ClumpSpinPerFrame * step);
    }

    // 기울기가 다른 납작한 궤도 여러 개를 도는 물방울들. 궤도의 뒤쪽 절반은 몸 뒤로 넘어가 작고 흐리게 보인다.
    void DrawOrbit(Vector2 center, Color color, float step)
    {
        orbitPhase = Mathf.Repeat(orbitPhase + Mathf.Lerp(OrbitMinSpeed, OrbitMaxSpeed, shownPower) * step, 360f);
        precession = Mathf.Repeat(precession + PrecessPerFrame * step, 360f);
        float radius = Mathf.Lerp(OrbitMinRadius, OrbitMaxRadius, shownPower) * appear;

        int index = 0;
        for (int ring = 0; ring < RingCount; ring++)
        {
            float tilt = (precession + ring * (180f / RingCount)) * Mathf.Deg2Rad;
            float tiltCos = Mathf.Cos(tilt);
            float tiltSin = Mathf.Sin(tilt);
            float ringPhase = orbitPhase + ring * (360f / (RingCount * HeadsPerRing));

            for (int head = 0; head < HeadsPerRing; head++)
            {
                float headAngle = ringPhase + head * (360f / HeadsPerRing);

                for (int ghost = 0; ghost <= GhostsPerHead; ghost++)
                {
                    float angle = (headAngle - ghost * GhostSpacing) * Mathf.Deg2Rad;
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);

                    // 궤도 평면 위의 점을 납작하게 누른 뒤 궤도의 기울기만큼 돌린다
                    float x = cos * radius;
                    float y = sin * radius * RingSquash;
                    var position = new Vector2(x * tiltCos - y * tiltSin, x * tiltSin + y * tiltCos);

                    float depth = -sin;                      // 1: 가장 앞, -1: 가장 뒤
                    float fade = 1f - ghost / (GhostsPerHead + 1f);
                    float size = (1f + DepthScale * depth) * (ghost == 0 ? OrbitHeadScale : OrbitTailScale * fade);
                    float alpha = fade * Mathf.Lerp(BackAlpha, 1f, (depth + 1f) * 0.5f) * appear;

                    SpriteRenderer renderer = orbit[index++];
                    Transform t = renderer.transform;
                    t.position = center + position;
                    t.localScale = new Vector3(size, size, 1f);
                    renderer.color = new Color(color.r, color.g, color.b, alpha);
                    renderer.sortingOrder = depth >= 0f ? frontOrder : backOrder;
                }
            }
        }
    }
}
