using UnityEngine;

/// <summary>
/// Математика попадания по броне.
///
/// Раньше VehicleModule делил толщину брони на |dot(flightDir, normal)| (то есть на cos).
/// Для кумулятивной БЧ это физически неверно: у FPV контактный взрыватель, он срабатывает
/// при касании (рикошета как у кинетической болванки нет), а пробитие струи на косых углах
/// падает лишь на десятки процентов. Из-за деления на cos касание по грани BoxCollider-а
/// раздувало броню в 5–10 раз, и урон схлопывался до минимума.
/// </summary>
public static class ArmorModel
{
    /// <summary>
    /// Нижняя граница косинуса угла встречи. Для контактного взрывателя рикошета нет,
    /// а пробитие струи на косых углах падает незначительно: clamp не даёт касанию
    /// ребра BoxCollider-а превратить 100 мм брони в 1000 мм.
    /// </summary>
    public const float MinIncidenceCos = 0.55f;

    /// <summary>Доля урона, проходящая за непробитую преграду (заброневое действие: осколки, клин, приборы).</summary>
    public const float SpallShare = 0.25f;

    /// <summary>
    /// Стойкость брони к фугасно-осколочному действию: осколки — плохие пробиватели,
    /// поэтому одна и та же толщина держит их в 1.5 раза лучше, чем кумулятивную струю.
    /// </summary>
    public const float SplashArmorFactor = 1.5f;

    /// <summary>
    /// Доля урона, которую получает сама навесная броня (мангал, решётки, экраны).
    /// Такие элементы — тонкий металл: струю они гасят, но разрушаются сами.
    /// </summary>
    public const float DeflectorStructuralShare = 0.45f;

    /// <summary>Порог "толщины", выше которого броня считается гасителем струи, а не плитой.</summary>
    public const float DeflectorArmorThreshold = 500f;

    /// <summary>Дистанция контакта, при которой считается, что заряд сработал прямо на решётке.</summary>
    public const float DeflectorContactRange = 0.35f;

    /// <summary>Множитель урона для модулей в «тени» навесной брони (заряд на решётке / решётка перекрывает цель).</summary>
    public const float DeflectorBlastShield = 0.15f;

    /// <summary>Минимальный проходящий урон при любом попадании (следы, осколки, приборы).</summary>
    public const float MinDamage = 1f;

    /// <summary>
    /// Косинус угла между направлением полёта и нормалью преграды:
    /// 1 — удар в нормаль, 0 — скольжение вдоль брони.
    /// </summary>
    public static float IncidenceCos(Vector3 flightDirection, Vector3 hitNormal)
    {
        if (flightDirection.sqrMagnitude < 1e-6f || hitNormal.sqrMagnitude < 1e-6f)
            return 0.5f; // нет валидных данных — считаем средний угол

        return Mathf.Abs(Vector3.Dot(flightDirection.normalized, hitNormal.normalized));
    }

    /// <summary>
    /// Приведение толщины по углу встречи: 1.0 в нормаль … 1/0.55 ≈ 1.82 при скольжении.
    /// Ограничение снизу — принципиальное: это не кинетика, а кумулятивная струя.
    /// </summary>
    public static float ObliquityFactor(float incidenceCos)
    {
        return 1f / Mathf.Clamp(incidenceCos, MinIncidenceCos, 1f);
    }

    /// <summary>
    /// Коэффициент стойкости преграды для конкретной БЧ (для прямого попадания).
    /// Осколки — плохие пробиватели, термобарика занимает промежуточное положение,
    /// кумулятивная струя — эталон.
    /// </summary>
    public static float WarheadArmorFactor(WarheadType warhead)
    {
        switch (warhead)
        {
            case WarheadType.HE_Frag: return SplashArmorFactor;
            case WarheadType.Thermobaric: return 1.2f;
            default: return 1f;
        }
    }

    public static float EffectiveArmor(float armorMm, float incidenceCos, float armorFactor)
    {
        return Mathf.Max(0f, armorMm) * ObliquityFactor(incidenceCos) * armorFactor;
    }

    /// <summary>
    /// Урон после преграды. rawDamage и armorThickness в проекте уже в "мм RHA",
    /// поэтому сравнение прямое.
    ///
    /// Модель монотонная: остаточное пробитие + гарантированное заброневое действие.
    /// Без второго слагаемого у границы пробития получается разрыв — разрыв в 1 м
    /// наносил бы меньше урона, чем в 1.5 м.
    /// </summary>
    public static float ResolveDamage(float rawDamage, float armorMm, float incidenceCos,
                                      WarheadType warhead, bool isSplash = false)
    {
        if (rawDamage <= 0f) return 0f;

        float armorFactor = isSplash ? SplashArmorFactor : WarheadArmorFactor(warhead);
        float armor = EffectiveArmor(armorMm, incidenceCos, armorFactor);

        float penetrated = Mathf.Max(0f, rawDamage - armor);
        float spall = Mathf.Min(rawDamage, armor) * SpallShare;

        return Mathf.Max(MinDamage, penetrated + spall);
    }
}

/// <summary>
/// Пространственная модель взрыва.
///
/// Раньше урон считался как baseDamage * (1 - d / radius), где d — расстояние до
/// transform.position коллайдера. У модулей техники transform.position совпадает с корнем
/// машины, поэтому дистанция мерилась до центра корпуса: разрыв у колеса не доставал
/// до колеса вообще. Здесь дистанция берётся до поверхности коллайдера (см. ExplosionService),
/// а затухание — по импульсу близкого разрыва ~1/r² с ограничением у центра.
/// </summary>
public static class BlastModel
{
    /// <summary>Радиус полного поражения по умолчанию: 37.5% от радиуса разлёта осколков.</summary>
    public const float DefaultLethalFraction = 0.375f;

    /// <summary>Явный lethalRadius (если задан) либо доля от общего радиуса.</summary>
    public static float LethalRadius(float radius, float explicitLethalRadius)
    {
        if (radius <= 0f) return 0f;
        if (explicitLethalRadius <= 0f) return radius * DefaultLethalFraction;

        return Mathf.Min(explicitLethalRadius, radius);
    }

    /// <summary>
    /// Доля урона на дистанции d: 1.0 в эпицентре, ~0.5 на lethalRadius, 0 за радиусом разлёта.
    /// Жёсткая граница радиуса физична: осколки дальше не летят.
    /// </summary>
    public static float Falloff(float distance, float radius, float lethalRadius)
    {
        if (radius <= 0f) return 0f;

        float d = Mathf.Max(0f, distance);
        if (d >= radius) return 0f;

        float lethal = Mathf.Clamp(lethalRadius, 0.05f, radius);

        return (lethal * lethal) / (lethal * lethal + d * d);
    }
}
