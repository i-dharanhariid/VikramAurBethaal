using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class Betaal : MonoBehaviour
{
    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip welcomeClip;
    public AudioClip flybackClip;
    public AudioClip agreeClip;
    public List<AudioClip> storyClips;

    [Header("Story Subtitles")]
    public List<string> storyTexts;
    public TextMeshProUGUI subtitleText;
    public float lettersPerSecond = 20f;
    public float sentencePauseSeconds = 1.2f;

    [Header("Ending Subtitles")]
    [Tooltip("Centre-screen TMP used only for Betaal's final agree speech.")]
    public TextMeshProUGUI centreSubtitleText;
    [Tooltip("The text Betaal speaks when agreeing to accompany the king (subtitled centre-screen).")]
    public string agreeText = "";

    [Header("Follow Settings")]
    public Transform followTarget;
    public Vector3 attachOffset = new Vector3(0f, 0.5f, -0.5f);
    public float followSpeed = 5f;
    public float orbitRadius = 1.2f;
    public float orbitSpeed = 40f;

    [Header("Scale")]
    public Vector3 attachedScale = new Vector3(0.6f, 0.6f, 0.6f);

    [Header("Spawn Point")]
    public Transform spawnPoint;

    [Header("Flyback")]
    public float flybackSpeed = 8f;

    private Vector3 _defaultScale;
    private Quaternion _defaultRotation;

    private bool _isAttached;
    private bool _hasAttached;
    private bool _waitingForExit;

    private int _currentStoryIndex;
    private float _orbitAngle;
    private Coroutine _typingCoroutine;

    public bool IsFlyingBack { get; private set; }

    private void Start()
    {
        _defaultScale = transform.localScale;
        _defaultRotation = transform.rotation;

        if (subtitleText != null)
            subtitleText.text = "";
    }

    private void Update()
    {
        HandleAttachedMovement();
        HandleFlyback();
    }

    private void HandleAttachedMovement()
    {
        if (!_isAttached || followTarget == null)
            return;

        _orbitAngle += orbitSpeed * Time.deltaTime;

        float rad = _orbitAngle * Mathf.Deg2Rad;

        Vector3 orbitOffset = new Vector3(
            Mathf.Sin(rad) * orbitRadius,
            attachOffset.y,
            Mathf.Cos(rad) * orbitRadius
        );

        Vector3 targetPos = followTarget.position + orbitOffset;

        transform.position = Vector3.Lerp(
            transform.position,
            targetPos,
            Time.deltaTime * followSpeed
        );

        Vector3 lookDir = followTarget.position - transform.position;

        if (lookDir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Lerp(
                transform.rotation,
                Quaternion.LookRotation(lookDir),
                Time.deltaTime * followSpeed
            );
        }
    }

    private void HandleFlyback()
    {
        if (!IsFlyingBack || spawnPoint == null)
            return;

        transform.position = Vector3.MoveTowards(
            transform.position,
            spawnPoint.position,
            flybackSpeed * Time.deltaTime
        );

        transform.rotation = Quaternion.Lerp(
            transform.rotation,
            spawnPoint.rotation,
            flybackSpeed * Time.deltaTime
        );

        transform.localScale = Vector3.Lerp(
            transform.localScale,
            _defaultScale,
            flybackSpeed * Time.deltaTime
        );

        if (Vector3.Distance(transform.position, spawnPoint.position) < 0.05f)
        {
            SnapToSpawn();
            IsFlyingBack = false;
        }
    }

    public void OnKingEntered()
    {
        if (_hasAttached)
            return;

        if (welcomeClip != null)
        {
            audioSource.clip = welcomeClip;
            audioSource.Play();
        }

        _waitingForExit = true;
    }

    public void OnKingExitedTrigger()
    {
        if (!_waitingForExit)
            return;

        _waitingForExit = false;

        Attach();
    }

    public void Attach()
    {
        _hasAttached = true;
        _isAttached = true;
        IsFlyingBack = false;

        transform.localScale = attachedScale;

        if (_currentStoryIndex >= storyClips.Count)
        {
            Debug.Log("No more stories available.");
            return;
        }

        audioSource.clip = storyClips[_currentStoryIndex];
        audioSource.Play();

        if (subtitleText != null &&
            _currentStoryIndex < storyTexts.Count)
        {
            if (_typingCoroutine != null)
                StopCoroutine(_typingCoroutine);

            _typingCoroutine = StartCoroutine(
                TypeSentences(storyTexts[_currentStoryIndex])
            );
        }
    }

    public void Flyback()
    {
        _isAttached = false;
        IsFlyingBack = true;

        StopSubtitles();

        audioSource.Stop();

        if (flybackClip != null)
        {
            audioSource.clip = flybackClip;
            audioSource.Play();
        }
    }

    /// <summary>
    /// Plays Betaal's agree clip and types agreeText on centreSubtitleText.
    /// Returns a Coroutine that LevelManager can yield on — completes when
    /// the audio finishes (or agreeText is fully typed, whichever is longer).
    /// </summary>
    public Coroutine PlayAgreeSequence()
    {
        audioSource.Stop();

        if (centreSubtitleText != null)
            centreSubtitleText.text = "";

        return StartCoroutine(AgreeSequence());
    }

    private IEnumerator AgreeSequence()
    {
        if (agreeClip != null)
        {
            audioSource.clip = agreeClip;
            audioSource.Play();
        }

        // Type the agree text centre-screen in parallel with audio.
        if (centreSubtitleText != null && !string.IsNullOrEmpty(agreeText))
        {
            if (_typingCoroutine != null)
                StopCoroutine(_typingCoroutine);

            _typingCoroutine = StartCoroutine(TypeOnTarget(agreeText, centreSubtitleText));
        }

        // Wait for audio to finish (or a minimum beat if no clip assigned).
        float waitTime = agreeClip != null ? agreeClip.length : 3f;
        yield return new WaitForSeconds(waitTime);

        // Clean up subtitle after audio ends.
        if (_typingCoroutine != null)
        {
            StopCoroutine(_typingCoroutine);
            _typingCoroutine = null;
        }

        if (centreSubtitleText != null)
            centreSubtitleText.text = "";
    }

    /// <summary>Types text onto an arbitrary TMP target (used for centre subtitle).</summary>
    private IEnumerator TypeOnTarget(string fullText, TextMeshProUGUI target)
    {
        List<string> sentences = SplitIntoSentences(fullText);
        float delay = 1f / lettersPerSecond;

        foreach (string sentence in sentences)
        {
            target.text = "";

            foreach (char c in sentence)
            {
                target.text += c;
                yield return new WaitForSeconds(delay);
            }

            yield return new WaitForSeconds(sentencePauseSeconds);
            target.text = "";
            yield return new WaitForSeconds(0.2f);
        }
    }

    public void SnapToSpawn()
    {
        if (spawnPoint == null)
            return;

        transform.SetPositionAndRotation(
            spawnPoint.position,
            spawnPoint.rotation
        );

        transform.localScale = _defaultScale;
    }

    public void ResetState()
    {
        _isAttached = false;
        IsFlyingBack = false;
        _waitingForExit = false;
        _hasAttached = false;

        StopSubtitles();

        audioSource.Stop();

        SnapToSpawn();
    }

    public void MarkCurrentStoryTold()
    {
        _currentStoryIndex++;
    }

    private void StopSubtitles()
    {
        if (_typingCoroutine != null)
        {
            StopCoroutine(_typingCoroutine);
            _typingCoroutine = null;
        }

        if (subtitleText != null)
            subtitleText.text = "";
    }

    private IEnumerator TypeSentences(string fullText)
    {
        List<string> sentences = SplitIntoSentences(fullText);

        foreach (string sentence in sentences)
        {
            subtitleText.text = "";

            float delay = 1f / lettersPerSecond;

            foreach (char c in sentence)
            {
                subtitleText.text += c;
                yield return new WaitForSeconds(delay);
            }

            yield return new WaitForSeconds(sentencePauseSeconds);

            subtitleText.text = "";

            yield return new WaitForSeconds(0.2f);
        }
    }

    private List<string> SplitIntoSentences(string text)
    {
        List<string> result = new();
        System.Text.StringBuilder current = new();

        foreach (char c in text)
        {
            current.Append(c);

            if (c == '.' || c == '!' || c == '?')
            {
                result.Add(current.ToString().Trim());
                current.Clear();
            }
        }

        if (current.Length > 0)
            result.Add(current.ToString().Trim());

        return result;
    }
}