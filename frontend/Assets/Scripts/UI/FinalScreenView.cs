using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ResortIsland.Save;
using ResortIsland.Waves;

namespace ResortIsland.UI
{
    public class FinalScreenView : MonoBehaviour, IFinalScreenView
    {
        [Header("Panel")]
        [SerializeField] private SlidePanel panel;

        [Header("Súhrn hry")]
        [SerializeField] private TMP_Text resortValueText;
        [SerializeField] private TMP_Text satisfactionText;
        [SerializeField] private TMP_Text movesBeforeText;
        [SerializeField] private TMP_Text movesInText;

        [Header("Hodnotenia vĺn")]
        [SerializeField] private RectTransform waveRows;
        [SerializeField] private FinalWaveRowView rowTemplate;

        [Header("Tlačidlo")]
        [SerializeField] private Button playAgainButton;

        private readonly List<GameObject> rows = new List<GameObject>();

        public event Action PlayAgain;

        private void OnEnable()
        {
            if (playAgainButton != null)
                playAgainButton.onClick.AddListener(OnPlayAgainClicked);
        }

        private void OnDisable()
        {
            if (playAgainButton != null)
                playAgainButton.onClick.RemoveListener(OnPlayAgainClicked);
        }

        public void Show(FinalSummary summary)
        {
            if (resortValueText != null)
                resortValueText.text = summary.ResortValue.ToString("N0");
            if (satisfactionText != null)
                satisfactionText.text = $"{Mathf.RoundToInt((float)summary.AverageSatisfaction)}%";
            if (movesBeforeText != null)
                movesBeforeText.text = summary.MovesBeforeWave.ToString();
            if (movesInText != null)
                movesInText.text = summary.MovesInWave.ToString();

            BuildRows(summary.Waves);
            panel.Open();
        }

        private void BuildRows(IReadOnlyList<WaveRecordSave> waves)
        {
            foreach (GameObject row in rows)
                Destroy(row);
            rows.Clear();

            if (rowTemplate == null || waveRows == null)
                return;

            foreach (WaveRecordSave wave in waves)
            {
                FinalWaveRowView row = Instantiate(rowTemplate, waveRows);
                row.gameObject.SetActive(true);
                row.Set(wave.wave, wave.rating, wave.satisfaction);
                rows.Add(row.gameObject);
            }
        }

        private void OnPlayAgainClicked() => PlayAgain?.Invoke();
    }
}