using UnityEngine;
using UnityEngine.UI;

public class SettingsMenu : MonoBehaviour
{
    public Slider volumeSlider;
    public Slider brightnessSlider;
    public Image brightnessOverlay;

    private void Start()
    {
        if (volumeSlider != null)
        {
            volumeSlider.onValueChanged.RemoveAllListeners();
            volumeSlider.value = AudioListener.volume;
            volumeSlider.onValueChanged.AddListener(SetVolume);
        }

        if (brightnessSlider != null)
        {
            float defaultBrightness = 1f;

            if (brightnessOverlay != null)
            {
                defaultBrightness = 1f - brightnessOverlay.color.a;
            }

            brightnessSlider.onValueChanged.RemoveAllListeners();
            brightnessSlider.value = defaultBrightness;
            brightnessSlider.onValueChanged.AddListener(SetBrightness);
        }
    }

    public void SetVolume(float value)
    {
        AudioListener.volume = value;
    }

    public void SetBrightness(float value)
    {
        if (brightnessOverlay != null)
        {
            Color color = brightnessOverlay.color;
            color.a = 1f - value;
            brightnessOverlay.color = color;
        }
    }
}