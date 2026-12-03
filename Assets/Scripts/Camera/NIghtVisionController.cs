using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class NightVisionController : MonoBehaviour
{
    [Header("Профиль дрона")]
    [SerializeField] private DroneConfig config;

    [Header("Ссылки")]
    [Tooltip("ИК-прожектор (Spotlight), который освещает сцену в темноте")]
    [SerializeField] private Light irSpotlight;
    [Tooltip("Имя Full Screen Pass Renderer Feature в URP Asset")]
    [SerializeField] private string rendererFeatureName = "Night Vision Feature";

    public bool isNightVisionActive = false;

    private ScriptableRendererFeature nvFeature;

    private void Awake()
    {
        // 1. Ищем фичу ночного видения в настройках URP-рендерера
        var urpAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urpAsset != null)
        {
            // Берём первый рендерер (обычно это PC_Renderer)
            var rendererDataList = typeof(UniversalRenderPipelineAsset)
                .GetField("m_RendererDataList", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(urpAsset) as ScriptableRendererData[];

            if (rendererDataList != null && rendererDataList.Length > 0)
            {
                // Ищем фичу по имени
                foreach (var feature in rendererDataList[0].rendererFeatures)
                {
                    if (feature.name == rendererFeatureName)
                    {
                        nvFeature = feature;
                        break;
                    }
                }
            }
        }

        if (nvFeature == null)
        {
            Debug.LogError($"[NV] Не найдена фича RendererFeature с именем '{rendererFeatureName}' в URP Asset!");
        }

        // 2. Настраиваем ИК-прожектор из конфига
        if (irSpotlight != null && config != null)
        {
            irSpotlight.range = config.irRange;
            irSpotlight.spotAngle = config.irSpotAngle;
            irSpotlight.intensity = config.irIntensity;
            // ИК-свет невидим глазом, но его видит камера ПНВ
            irSpotlight.color = Color.white;
        }
    }

    private void Start()
    {
        // Принудительно выключаем ПНВ на старте
        SetNightVisionState(false);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return; // пауза: клавиша N не переключает ПНВ

        if (config != null && !config.hasNightVision)
        {
            if (isNightVisionActive) SetNightVisionState(false);
            return;
        }

        KeyCode toggleKey = (config != null) ? config.nvToggleKey : KeyCode.N;

        if (Input.GetKeyDown(toggleKey))
        {
            SetNightVisionState(!isNightVisionActive);
        }
    }

    private void SetNightVisionState(bool active)
    {
        isNightVisionActive = active;

        // Включаем/выключаем саму фичу постобработки
        if (nvFeature != null)
        {
            nvFeature.SetActive(active);
        }

        // Включаем/выключаем ИК-прожектор (он нужен для освещения сцены)
        if (irSpotlight != null)
        {
            irSpotlight.enabled = active;
        }
    }

    // Страховка при выходе: если ПНВ был активирован (например, на паузе),
    // не оставляем его включённым, чтобы эффект не залип на следующем борту.
    private void OnDisable()
    {
        if (isNightVisionActive)
        {
            SetNightVisionState(false);
        }
    }
}
