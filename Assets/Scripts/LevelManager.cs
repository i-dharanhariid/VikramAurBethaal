using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using VikramAndBetaal;

public class LevelManager : MonoBehaviour
{
    /// <summary>
    /// Per-level answer configuration.
    /// Tick leftCorrect, rightCorrect, or both.
    /// </summary>
    [System.Serializable]
    public class LevelConfig
    {
        [Tooltip("A label so you can identify the level in the Inspector.")]
        public string levelLabel = "Level";

        [Tooltip("Tick if walking into the LEFT path trigger counts as a correct answer.")]
        public bool leftCorrect = false;

        [Tooltip("Tick if walking into the RIGHT path trigger counts as a correct answer.")]
        public bool rightCorrect = true;
    }

    [Header("References")]
    public Betaal betaal;
    public HazardHitReceiver hazardHitReceiver;

    public Transform playerTransform;
    public Transform playerSpawnPoint;

    [Header("UI")]
    public Slider progressSlider;
    public Image fadePanel;
    public TextMeshProUGUI levelDisplayText;

    [Tooltip("How long 'Level X / 10' stays fully visible before fading out.")]
    public float levelDisplayHoldDuration = 2f;

    [Tooltip("How long the level text takes to fade in and out.")]
    public float levelDisplayFadeDuration = 0.4f;

    [Header("Final Level UI")]
    [Tooltip("The area trigger GameObject placed before the fork on level 10. " +
             "LevelManager enables/disables it automatically.")]
    public GameObject finalLevelTrigger;

    [Tooltip("Second slider driven during the final level countdown.")]
    public Slider countdownSlider;

    [Tooltip("Clock ticking AudioSource played during the final countdown.")]
    public AudioSource countdownAudioSource;

    [Tooltip("How many seconds the player must wait silently on the final level.")]
    public float finalLevelWaitDuration = 8f;

    [Header("Final Level End Questions")]
    [Tooltip("Shown after the final level if the player walked LEFT on level 10.\n" +
             "Challenge them to defend the right answer.")]
    public string questionForLeftPath = "";

    [Tooltip("Shown after the final level if the player walked RIGHT on level 10.\n" +
             "Challenge them to defend the left answer.")]
    public string questionForRightPath = "";

    [Tooltip("TMP text inside the canvas (above fadePanel in sort order) that displays the closing question.")]
    public TextMeshProUGUI closingQuestionText;

    [Tooltip("How long the closing question stays on screen before fading back in.")]
    public float questionDisplayDuration = 5f;

    [Header("Level Configuration")]
    [Tooltip("One entry per level (10 total). " +
             "Tick leftCorrect / rightCorrect per level. Both can be ticked for a free-pass level.")]
    public List<LevelConfig> levels = new List<LevelConfig>();

    [Header("Settings")]
    public int totalLevels = 10;
    public float fadeDuration = 0.5f;
    public float blackScreenDuration = 0.5f;

    [Tooltip("Seconds after Betaal starts flying before the screen fades to black.")]
    public float flybackFadeDelay = 1.5f;

    private int _currentStreak;
    private bool _choiceMade;
    private bool _lastStoryChoiceWasRight;
    private Coroutine _countdownCoroutine;
    private Coroutine _levelDisplayCoroutine;

    private void Start()
    {
        progressSlider.maxValue = totalLevels;
        progressSlider.value = 0;

        // Countdown slider is hidden until the player enters the final area trigger.
        if (countdownSlider != null)
        {
            countdownSlider.maxValue = 1f;
            countdownSlider.value = 0f;
            countdownSlider.gameObject.SetActive(false);
        }

        // Level display starts invisible; UpdateLevelDisplay() fades it in.
        if (levelDisplayText != null)
            levelDisplayText.color = new Color(
                levelDisplayText.color.r,
                levelDisplayText.color.g,
                levelDisplayText.color.b,
                0f);

        if (closingQuestionText != null)
            closingQuestionText.color = new Color(
                closingQuestionText.color.r,
                closingQuestionText.color.g,
                closingQuestionText.color.b,
                0f);

        if (levels.Count == 0)
        {
            for (int i = 0; i < totalLevels; i++)
                levels.Add(new LevelConfig { levelLabel = $"Level {i + 1}", rightCorrect = true });

            Debug.LogWarning("[LevelManager] Levels list was empty — auto-filled with rightCorrect=true for all levels. " +
                             "Configure per-level answers in the Inspector.");
        }

        RefreshFinalLevelTrigger();
        UpdateLevelDisplay();
        StartCoroutine(FadeInOnStart());
    }

    // ─────────────────────────────────────────────
    // Path trigger entry points
    // Wire the LEFT  trigger's onTriggerEnter → LevelManager.OnLeftPathEntered
    // Wire the RIGHT trigger's onTriggerEnter → LevelManager.OnRightPathEntered
    // ─────────────────────────────────────────────

    /// <summary>Called by the LEFT path area trigger when the player walks into it.</summary>
    public void OnLeftPathEntered()
    {
        // On level 10, entering any path is the wrong ending — show question, end game.
        if (_currentStreak == totalLevels - 1)
        {
            OnFinalLevelPathEntered(wentRight: false);
            return;
        }

        bool correct = CurrentLevelConfig().leftCorrect;

        // Record direction on the last story level (level 9 = index 8)
        if (_currentStreak == totalLevels - 2)
            _lastStoryChoiceWasRight = false;

        ChosenPath(correct);
    }

    /// <summary>Called by the RIGHT path area trigger when the player walks into it.</summary>
    public void OnRightPathEntered()
    {
        // On level 10, entering any path is the wrong ending — show question, end game.
        if (_currentStreak == totalLevels - 1)
        {
            OnFinalLevelPathEntered(wentRight: true);
            return;
        }

        bool correct = CurrentLevelConfig().rightCorrect;

        // Record direction on the last story level (level 9 = index 8)
        if (_currentStreak == totalLevels - 2)
            _lastStoryChoiceWasRight = true;

        ChosenPath(correct);
    }

    /// <summary>Returns the LevelConfig for the level the player is currently on.</summary>
    private LevelConfig CurrentLevelConfig()
    {
        int index = Mathf.Clamp(_currentStreak, 0, levels.Count - 1);
        return levels[index];
    }

    private IEnumerator FadeInOnStart()
    {
        fadePanel.color = new Color(0, 0, 0, 1);

        yield return Fade(1, 0);
    }

    public void OnKingEnteredBetaalTrigger()
    {
        betaal.OnKingEntered();
    }

    public void OnKingExitedBetaalTrigger()
    {
        betaal.OnKingExitedTrigger();
    }

    // ─────────────────────────────────────────────
    // Final level (level 10) — silence trial
    // ─────────────────────────────────────────────

    /// <summary>
    /// Called by Interactible.cs OnTriggerEnter when the player steps into the
    /// final-level area trigger (the one placed before the fork on level 10).
    /// Starts the countdown. If the player survives the full duration without
    /// entering either path, the game is won.
    /// </summary>
    public void OnFinalLevelTriggerEntered()
    {
        if (_choiceMade) return;
        if (_currentStreak != totalLevels - 1) return;
        if (_countdownCoroutine != null) return;

        if (countdownSlider != null)
        {
            countdownSlider.value = 0f;
            countdownSlider.gameObject.SetActive(true);
        }

        _countdownCoroutine = StartCoroutine(FinalLevelCountdown());
    }

    private IEnumerator FinalLevelCountdown()
    {
        if (countdownAudioSource != null)
            countdownAudioSource.Play();

        float elapsed = 0f;

        while (elapsed < finalLevelWaitDuration)
        {
            elapsed += Time.deltaTime;

            if (countdownSlider != null)
                countdownSlider.value = elapsed / finalLevelWaitDuration;

            yield return null;
        }

        // Countdown completed — player stayed silent. Win.
        _countdownCoroutine = null;

        if (countdownAudioSource != null)
            countdownAudioSource.Stop();

        StartCoroutine(HandleFinalLevelWin());
    }

    private IEnumerator HandleFinalLevelWin()
    {
        _choiceMade = true;

        if (countdownAudioSource != null)
            countdownAudioSource.Stop();

        if (countdownSlider != null)
            countdownSlider.gameObject.SetActive(false);

        yield return betaal.PlayAgreeSequence();

        Debug.Log("[LevelManager] Final level won — Betaal concedes.");
    }

    // ─────────────────────────────────────────────
    // Final level wrong ending — player chose a path instead of silence
    // ─────────────────────────────────────────────

    /// <summary>
    /// Called when the player enters a left or right path on level 10.
    /// Cancels the countdown, shows the closing question, and ends the game.
    /// No reset loop — this is a terminal state.
    /// </summary>
    private void OnFinalLevelPathEntered(bool wentRight)
    {
        if (_choiceMade) return;

        CancelCountdownIfRunning();

        _choiceMade = true;
        StartCoroutine(HandleFinalLevelWrongPath(wentRight));
    }

    private IEnumerator HandleFinalLevelWrongPath(bool wentRight)
    {
        //--------------------------------
        // 1. Betaal flies back — player
        //    broke silence, so Betaal leaves.
        //--------------------------------

        betaal.Flyback();

        yield return new WaitForSeconds(flybackFadeDelay);

        //--------------------------------
        // 2. Fade to black.
        //--------------------------------

        yield return Fade(0f, 1f);

        //--------------------------------
        // 3. Teleport player back to spawn
        //    while screen is black.
        //--------------------------------

        if (playerTransform != null && playerSpawnPoint != null)
        {
            CharacterController cc = playerTransform.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            playerTransform.SetPositionAndRotation(playerSpawnPoint.position, playerSpawnPoint.rotation);
            if (cc != null) cc.enabled = true;
        }

        betaal.ResetState();
        hazardHitReceiver?.ResetHits();

        //--------------------------------
        // 4. Show closing question over
        //    the black screen using FadeTMP —
        //    no separate panel needed, text
        //    sits above fadePanel in the canvas.
        //--------------------------------

        if (closingQuestionText != null)
        {
            closingQuestionText.text = wentRight ? questionForRightPath : questionForLeftPath;
            yield return FadeTMP(closingQuestionText, 0f, 1f, levelDisplayFadeDuration);
        }

        //--------------------------------
        // 5. Hold the question on screen.
        //--------------------------------

        yield return new WaitForSeconds(questionDisplayDuration);

        //--------------------------------
        // 6. Fade question text back out.
        //--------------------------------

        if (closingQuestionText != null)
            yield return FadeTMP(closingQuestionText, 1f, 0f, levelDisplayFadeDuration);

        //--------------------------------
        // 7. Fade back in — player is at
        //    spawn, level 10 resets to 0.
        //--------------------------------

        _currentStreak = 0;
        progressSlider.value = _currentStreak;

        RefreshFinalLevelTrigger();
        UpdateLevelDisplay();

        yield return Fade(1f, 0f);

        _choiceMade = false;
    }

    /// <summary>
    /// Enables the final-level area trigger only when the player is on level 10.
    /// Called after every streak change.
    /// </summary>
    private void RefreshFinalLevelTrigger()
    {
        if (finalLevelTrigger == null) return;
        finalLevelTrigger.SetActive(_currentStreak == totalLevels - 1);
    }

    private void UpdateLevelDisplay()
    {
        if (levelDisplayText == null) return;

        if (_levelDisplayCoroutine != null)
            StopCoroutine(_levelDisplayCoroutine);

        levelDisplayText.text = $"Level {_currentStreak + 1} / {totalLevels}";
        _levelDisplayCoroutine = StartCoroutine(FadeLevelDisplay());
    }

    private IEnumerator FadeLevelDisplay()
    {
        // Fade in
        yield return FadeTMP(levelDisplayText, 0f, 1f, levelDisplayFadeDuration);

        // Hold
        yield return new WaitForSeconds(levelDisplayHoldDuration);

        // Fade out
        yield return FadeTMP(levelDisplayText, 1f, 0f, levelDisplayFadeDuration);

        _levelDisplayCoroutine = null;
    }

    private IEnumerator FadeTMP(TextMeshProUGUI tmp, float from, float to, float duration)
    {
        float elapsed = 0f;
        Color c = tmp.color;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float a = Mathf.Lerp(from, to, elapsed / duration);
            tmp.color = new Color(c.r, c.g, c.b, a);
            yield return null;
        }

        tmp.color = new Color(c.r, c.g, c.b, to);
    }

    /// <summary>
    /// Cancels an in-progress countdown (called when player enters left/right
    /// path mid-countdown, which resets streak back to 0).
    /// </summary>
    private void CancelCountdownIfRunning()
    {
        if (_countdownCoroutine == null) return;

        StopCoroutine(_countdownCoroutine);
        _countdownCoroutine = null;

        if (countdownAudioSource != null)
            countdownAudioSource.Stop();

        if (countdownSlider != null)
        {
            countdownSlider.value = 0f;
            countdownSlider.gameObject.SetActive(false);
        }
    }

    // ─────────────────────────────────────────────

    /// <summary>
    /// Called by HazardHitReceiver when the player takes 3 hits in one level.
    /// Fades to black, resets player and Betaal without advancing streak.
    /// </summary>
    public void ResetCurrentLevel()
    {
        if (_choiceMade) return;
        StartCoroutine(HandleLevelReset());
    }

    private IEnumerator HandleLevelReset()
    {
        _choiceMade = true;

        CancelCountdownIfRunning();

        yield return Fade(0f, 1f);

        // Teleport player back to spawn
        if (playerTransform != null && playerSpawnPoint != null)
        {
            CharacterController cc = playerTransform.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            playerTransform.SetPositionAndRotation(playerSpawnPoint.position, playerSpawnPoint.rotation);
            if (cc != null) cc.enabled = true;
        }

        // Reset hazard hit count for this level
        hazardHitReceiver?.ResetHits();

        // Reset Betaal without advancing the story index
        betaal.ResetState();

        RefreshFinalLevelTrigger();
        UpdateLevelDisplay();

        yield return new WaitForSeconds(blackScreenDuration);

        yield return Fade(1f, 0f);

        _choiceMade = false;
    }

    public void ChosenPath(bool isCorrectPath)
    {
        if (_choiceMade)
            return;

        _choiceMade = true;

        StartCoroutine(HandleChoice(isCorrectPath));
    }

    private IEnumerator HandleChoice(bool isCorrectPath)
    {
        //--------------------------------
        // 0. Cancel any running final-level
        //    countdown — player entered a
        //    path mid-silence (wrong answer).
        //--------------------------------

        CancelCountdownIfRunning();

        //--------------------------------
        // 1. Betaal flies back visibly
        //    Fade starts after a short delay
        //    — we don't wait for Betaal to
        //    reach the spawn point.
        //--------------------------------

        betaal.Flyback();

        yield return new WaitForSeconds(flybackFadeDelay);

        //--------------------------------
        // 2. Fade to black
        //--------------------------------

        yield return Fade(0f, 1f);

        //--------------------------------
        // 3. Update progress
        //--------------------------------

        if (isCorrectPath)
            _currentStreak++;
        else
            _currentStreak = 0;

        progressSlider.value = _currentStreak;

        //--------------------------------
        // 4. Teleport player
        //    (safe to do mid black-screen)
        //--------------------------------

        if (playerTransform != null &&
            playerSpawnPoint != null)
        {
            CharacterController cc =
                playerTransform.GetComponent<CharacterController>();

            if (cc != null)
                cc.enabled = false;

            playerTransform.SetPositionAndRotation(
                playerSpawnPoint.position,
                playerSpawnPoint.rotation
            );

            if (cc != null)
                cc.enabled = true;
        }

        //--------------------------------
        // 5. Reset Betaal transforms
        //    (screen is black — no pop)
        //    Only advance the story index
        //    on a correct answer — wrong
        //    answer replays the same story.
        //--------------------------------

        if (isCorrectPath)
            betaal.MarkCurrentStoryTold();

        betaal.ResetState();

        // Reset hazard hit count for the next level
        hazardHitReceiver?.ResetHits();

        //--------------------------------
        // 5b. Refresh final trigger + display
        //--------------------------------

        RefreshFinalLevelTrigger();
        UpdateLevelDisplay();

        //--------------------------------
        // 6. Small black pause
        //--------------------------------

        yield return new WaitForSeconds(blackScreenDuration);

        //--------------------------------
        // 7. Fade back in
        //--------------------------------

        yield return Fade(1f, 0f);

        _choiceMade = false;
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;
        Color c = fadePanel.color;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;

            float alpha = Mathf.Lerp(
                from,
                to,
                elapsed / fadeDuration
            );

            fadePanel.color = new Color(
                c.r,
                c.g,
                c.b,
                alpha
            );

            yield return null;
        }

        fadePanel.color = new Color(
            c.r,
            c.g,
            c.b,
            to
        );
    }
}