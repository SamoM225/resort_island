using TMPro;
using UnityEngine;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    public class FinalWaveRowView : MonoBehaviour
    {
        [SerializeField] private TMP_Text waveText;
        [SerializeField] private TMP_Text ratingText;
        [SerializeField] private TMP_Text satisfactionText;

        public void Set(int wave, int rating, float satisfactionPercent)
        {
            if (waveText != null)
                waveText.text = $"Wave {wave}";
            if (ratingText != null)
                ratingText.text = rating >= WaveRating.Perfect ? "PERFECT" : $"{rating} / 5";
            if (satisfactionText != null)
                satisfactionText.text = $"{Mathf.RoundToInt(satisfactionPercent)}%";
        }
    }
}