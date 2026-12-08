using UnityEngine;

/// <summary>이펙트의 색을 바꾸는 방식.</summary>
public enum FxTintMode
{
    None = 0,       // 프리팹 색 그대로
    Multiply = 1,   // 원래 색에 곱한다(흰색이면 그대로, 어두운 색일수록 어두워진다)
    Replace = 2,    // 원래의 밝기와 투명도는 두고 색만 이 색으로 바꾼다
}

/// <summary>
/// 생성한 이펙트 오브젝트(자식 포함)의 전체 색을 바꾼다.
/// 파티클의 시작 색·수명 동안의 색, 스프라이트, 트레일, 라인의 색을 모두 고친다.
/// </summary>
public static class FxTint
{
    public static void Apply(GameObject root, FxTintMode mode, Color tint)
    {
        if (root == null || mode == FxTintMode.None) return;

        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.startColor = Tint(main.startColor, mode, tint);
            if (mode == FxTintMode.Replace)
            {
                // 수명 동안의 색 변화에 들어 있는 색도 같이 바꿔야 원래 색이 섞여 나오지 않는다
                ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
                if (col.enabled) col.color = Tint(col.color, mode, tint);
            }
        }
        foreach (SpriteRenderer sr in root.GetComponentsInChildren<SpriteRenderer>(true))
        {
            sr.color = Tint(sr.color, mode, tint);
        }
        foreach (TrailRenderer tr in root.GetComponentsInChildren<TrailRenderer>(true))
        {
            tr.colorGradient = Tint(tr.colorGradient, mode, tint);
        }
        foreach (LineRenderer lr in root.GetComponentsInChildren<LineRenderer>(true))
        {
            lr.colorGradient = Tint(lr.colorGradient, mode, tint);
        }
    }

    public static Color Tint(Color c, FxTintMode mode, Color tint)
    {
        switch (mode)
        {
            case FxTintMode.Multiply:
                return c * tint;
            case FxTintMode.Replace:
                float brightness = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                return new Color(tint.r * brightness, tint.g * brightness, tint.b * brightness, c.a * tint.a);
            default:
                return c;
        }
    }

    static Gradient Tint(Gradient g, FxTintMode mode, Color tint)
    {
        if (g == null) return null;
        GradientColorKey[] keys = g.colorKeys;
        GradientAlphaKey[] alphas = g.alphaKeys;
        for (int i = 0; i < keys.Length; i++)
        {
            Color c = Tint(keys[i].color, mode, new Color(tint.r, tint.g, tint.b, 1f));
            keys[i].color = c;
        }
        if (tint.a < 1f)
        {
            for (int i = 0; i < alphas.Length; i++) alphas[i].alpha *= tint.a;
        }
        var result = new Gradient { mode = g.mode };
        result.SetKeys(keys, alphas);
        return result;
    }

    static ParticleSystem.MinMaxGradient Tint(ParticleSystem.MinMaxGradient m, FxTintMode mode, Color tint)
    {
        switch (m.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(Tint(m.color, mode, tint));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(Tint(m.colorMin, mode, tint), Tint(m.colorMax, mode, tint));
            case ParticleSystemGradientMode.Gradient:
                return new ParticleSystem.MinMaxGradient(Tint(m.gradient, mode, tint));
            case ParticleSystemGradientMode.TwoGradients:
                return new ParticleSystem.MinMaxGradient(Tint(m.gradientMin, mode, tint), Tint(m.gradientMax, mode, tint));
            case ParticleSystemGradientMode.RandomColor:
                var r = new ParticleSystem.MinMaxGradient(Tint(m.gradient, mode, tint));
                r.mode = ParticleSystemGradientMode.RandomColor;
                return r;
            default:
                return m;
        }
    }
}
