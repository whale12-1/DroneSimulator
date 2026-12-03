using UnityEngine;

public class ReconHUD : MonoBehaviour
{
    [Header("Профиль Дрона")]
    [SerializeField] private DroneConfig config;

    [Header("Ссылки на компоненты")]
    [SerializeField] private TargetLockManager lockManager;
    [SerializeField] private DroneCameraModule cameraModule;
    [SerializeField] private FPVZoom zoomModule;

    // Подавление IMGUI на время титра главы/затемнения: OnGUI рисуется поверх
    // Overlay-канваса, поэтому без этого рамка захвата пробивалась поверх
    // баннера «ГЛАВА 2» и затемнения ScreenFader.
    private TrainingManager training;
    private ScreenFader screenFader;

    private Camera cam;
    private Texture2D pixelTexture;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        if (lockManager == null) lockManager = GetComponent<TargetLockManager>();
        if (cameraModule == null) cameraModule = GetComponent<DroneCameraModule>();
        if (zoomModule == null) zoomModule = GetComponent<FPVZoom>();

        training = FindAnyObjectByType<TrainingManager>(FindObjectsInactive.Include);
        screenFader = FindAnyObjectByType<ScreenFader>(FindObjectsInactive.Include);

        pixelTexture = new Texture2D(1, 1);
        pixelTexture.SetPixel(0, 0, Color.white);
        pixelTexture.Apply();
    }

    private void OnGUI()
    {
        if (SceneLoader.Instance != null && SceneLoader.Instance.IsLoading) return;

        if (MissionUIManager.IsHudHidden) return;
        if (screenFader != null && screenFader.IsFading) return;
        if (training != null && training.IsTransitioning) return;

        CameraType camType = (config != null) ? config.cameraType : (cameraModule != null ? cameraModule.CurrentCameraType : CameraType.StrikeFixed);
        if (camType != CameraType.ReconGimbal) return;

        Matrix4x4 previousMatrix = HudStyleService.Begin();

        // Tactical Metal: стальной основной цвет, красный — только захват цели.
        Color hudColor = TacticalUITheme.Steel;
        Color accentColor = TacticalUITheme.AccentRed;
        float lineWidth = HudStyleService.LineThickness((config != null) ? config.hudLineWidth : 2f);
        float minBoxSize = (config != null) ? config.minBoxSize : 20f;
        float crosshairSize = HudStyleService.CrosshairSize((config != null) ? config.crosshairSize : HudStyleService.DefaultCrosshairSize);
        LayerMask lrfMask = (config != null) ? config.lrfMask : (LayerMask)(~0);

        GUI.color = HudStyleService.ApplyAlpha(hudColor);
        GUIStyle style = new GUIStyle { fontSize = 12, fontStyle = FontStyle.Bold };
        style.normal.textColor = HudStyleService.Opaque(hudColor);

        // 1. Лазерный дальномер (LRF) по центру камеры
        Ray lrfRay = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float distance = 0f;
        Vector3 targetWorldPos = Vector3.zero;

        if (Physics.Raycast(lrfRay, out RaycastHit hit, 2000f, lrfMask))
        {
            distance = hit.distance;
            targetWorldPos = hit.point;
        }

        // 2. Перекрестие дальномера
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        float crosshairArm = crosshairSize * 0.5f;
        DrawRect(new Rect(center.x - crosshairArm, center.y - 1f, crosshairSize, 2f));
        DrawRect(new Rect(center.x - 1f, center.y - crosshairArm, 2f, crosshairSize));

        // 3. Информационный блок OSD (русский, как весь интерфейс)
        GUI.Label(new Rect(25, 25, 420, 20), "[КАМЕРА РАЗВЕДКИ АКТИВНА]", style);
        GUI.Label(new Rect(25, 45, 420, 20), $"ВЫС: {transform.position.y:F1} м  |  ДАЛЬНОСТЬ: {(distance > 0 ? $"{distance:F0} м" : "Н/Д")}", style);

        if (distance > 0)
        {
            GUI.Label(new Rect(25, 65, 420, 20), $"СЕТКА: X:{targetWorldPos.x:F0} Z:{targetWorldPos.z:F0}", style);
        }

        // 4. Адаптивная рамка цели
        if (lockManager != null && lockManager.currentLockedTarget != null)
        {
            TargetObject target = lockManager.currentLockedTarget;
            Renderer targetRenderer = target.GetComponentInChildren<Renderer>();

            if (targetRenderer != null)
            {
                Bounds bounds = targetRenderer.bounds;

                Vector3[] screenPoints = new Vector3[8];
                screenPoints[0] = cam.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.min.y, bounds.min.z));
                screenPoints[1] = cam.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.min.y, bounds.min.z));
                screenPoints[2] = cam.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.max.y, bounds.min.z));
                screenPoints[3] = cam.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.max.y, bounds.min.z));
                screenPoints[4] = cam.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.min.y, bounds.max.z));
                screenPoints[5] = cam.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.min.y, bounds.max.z));
                screenPoints[6] = cam.WorldToScreenPoint(new Vector3(bounds.min.x, bounds.max.y, bounds.max.z));
                screenPoints[7] = cam.WorldToScreenPoint(new Vector3(bounds.max.x, bounds.max.y, bounds.max.z));

                if (screenPoints[0].z > 0)
                {
                    float minX = screenPoints[0].x, maxX = screenPoints[0].x;
                    float minY = screenPoints[0].y, maxY = screenPoints[0].y;

                    for (int i = 1; i < 8; i++)
                    {
                        if (screenPoints[i].x < minX) minX = screenPoints[i].x;
                        if (screenPoints[i].x > maxX) maxX = screenPoints[i].x;
                        if (screenPoints[i].y < minY) minY = screenPoints[i].y;
                        if (screenPoints[i].y > maxY) maxY = screenPoints[i].y;
                    }

                    float width = Mathf.Max(maxX - minX, minBoxSize);
                    float height = Mathf.Max(maxY - minY, minBoxSize);

                    float centerX = (minX + maxX) * 0.5f;
                    float centerY = Screen.height - ((minY + maxY) * 0.5f);

                    Rect targetRect = new Rect(centerX - width * 0.5f, centerY - height * 0.5f, width, height);

                    GUI.color = HudStyleService.ApplyAlpha(accentColor);
                    style.normal.textColor = HudStyleService.Opaque(accentColor);

                    if (HudStyleService.TargetFrameVisible(true)) DrawBoxOutline(targetRect, lineWidth);

                    GUI.Label(new Rect(targetRect.x, targetRect.y - 18f, 240f, 20f), $"ЗАХВАТ: {target.targetName.ToUpper()}", style);
                    GUI.Label(new Rect(targetRect.x, targetRect.yMax + 2f, 240f, 20f), $"ДИСТ: {Vector3.Distance(transform.position, target.TargetPosition):F0} м", style);

                    GUI.color = HudStyleService.ApplyAlpha(hudColor);
                    style.normal.textColor = HudStyleService.Opaque(hudColor);
                }
            }
        }

        HudStyleService.End(previousMatrix);
    }

    private void DrawBoxOutline(Rect rect, float width)
    {
        DrawRect(new Rect(rect.x, rect.y, rect.width, width));
        DrawRect(new Rect(rect.x, rect.yMax - width, rect.width, width));
        DrawRect(new Rect(rect.x, rect.y, width, rect.height));
        DrawRect(new Rect(rect.xMax - width, rect.y, width, rect.height));
    }

    private void DrawRect(Rect rect)
    {
        if (pixelTexture != null) GUI.DrawTexture(rect, pixelTexture);
    }
}