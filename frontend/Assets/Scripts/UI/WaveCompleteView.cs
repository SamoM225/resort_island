using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    public class WaveCompleteView : MonoBehaviour, IWaveCompleteView, IWaveSummaryView
    {
        [Header("Panel")]
        [SerializeField] private SlidePanel panel;

        [Header("Hviezdičky")]
        [SerializeField] private Image[] starImages;
        [SerializeField] private Sprite starFull;
        [SerializeField] private Sprite starEmpty;
        [SerializeField] private GameObject perfectBadge;

        [Header("Texty")]
        [SerializeField] private TMP_Text satisfactionText;
        [SerializeField] private TMP_Text coinsText;

        [Header("Súhrn vlny")]
        [SerializeField] private TMP_Text servedText;
        [SerializeField] private GameObject goodRow;
        [SerializeField] private TMP_Text goodText;
        [SerializeField] private GameObject improveRow;
        [SerializeField] private TMP_Text improveText;

        [Header("Odmeny navyše")]
        [SerializeField] private TMP_Text energyText;
        [SerializeField] private TMP_Text resortValueText;

        [Header("Tlačidlo")]
        [SerializeField] private Button claimButton;

        public event Action Claimed;

        private void OnEnable()
        {
            if (claimButton != null)
                claimButton.onClick.AddListener(OnClaimClicked);
        }

        private void OnDisable()
        {
            if (claimButton != null)
                claimButton.onClick.RemoveListener(OnClaimClicked);
        }

        public void Show(int stars, bool perfect, int satisfactionPercent, int coins)
        {
            for (int i = 0; i < starImages.Length; i++)
                starImages[i].sprite = i < stars ? starFull : starEmpty;

            if (perfectBadge != null)
                perfectBadge.SetActive(perfect);

            satisfactionText.text = $"{satisfactionPercent}%";
            coinsText.text = $"+{coins} Coins";

            panel.Open();
        }

        public void ShowSummary(WaveSummary summary)
        {
            if (servedText != null)
                servedText.text = $"{summary.Served}/{summary.Total}";

            SetRow(goodRow, goodText, summary.WentWellText);
            SetRow(improveRow, improveText, summary.ImprovementText);

            if (energyText != null)
                energyText.text = $"+{summary.Energy} Energy";
            if (resortValueText != null)
                resortValueText.text = $"+{summary.ResortValue} Resort Value";
        }

        public void Hide() => panel.Close();

        private static void SetRow(GameObject row, TMP_Text label, string text)
        {
            bool has = !string.IsNullOrEmpty(text);
            if (row != null)
                row.SetActive(has);
            if (label != null && has)
                label.text = text;
        }

        private void OnClaimClicked() => Claimed?.Invoke();
    }
}