using UnityEngine;
using System.Collections.Generic;
using System.Collections;

public class BlendshapeController : MonoBehaviour
{
    [System.Serializable]
    public class SkinnedMeshRendererConfig
    {
        public SkinnedMeshRenderer skinnedMeshRenderer;
        public PhonemeBlendshapeMap[] phonemeToBlendshapeMaps;
    }

    [System.Serializable]
    public class PhonemeBlendshapeMap
    {
        public string phoneme;
        public string blendshapeName;
        [Range(0f, 100f)] public float targetWeight = 100f;
    }

    [System.Serializable]
    public class TransitionSettings 
    {
        [Tooltip("Fixed duration for each phoneme in seconds")]
        public float phonemeDuration = 0.15f;
        [Tooltip("Transition time between phonemes in seconds")]
        public float transitionTime = 0.08f;
        [Tooltip("How early to start blending to next phoneme (0-1)")]
        [Range(0, 1)] public float anticipation = 0.3f;
    }

    public SkinnedMeshRendererConfig[] skinnedMeshRendererConfigs;
    public TransitionSettings transitionSettings = new TransitionSettings();
    public bool debugMode = true;

    private Dictionary<string, Dictionary<string, float>> phonemeMappings = new Dictionary<string, Dictionary<string, float>>();
    private Dictionary<string, float> currentWeights = new Dictionary<string, float>();
    private Dictionary<string, float> targetWeights = new Dictionary<string, float>();
    private Queue<string> phonemeQueue = new Queue<string>();
    private string currentPhoneme;
    private float phonemeTimer;
    private bool isProcessing;

    void Awake() 
    {
        InitializeMappings();
        if (debugMode) Debug.Log("[BlendshapeController] Initialized");
    }

    void InitializeMappings() 
    {
        foreach (var config in skinnedMeshRendererConfigs) 
        {
            if (config.skinnedMeshRenderer == null) 
            {
                Debug.LogError("SkinnedMeshRenderer is not assigned!");
                continue;
            }

            foreach (var map in config.phonemeToBlendshapeMaps) 
            {
                int index = config.skinnedMeshRenderer.sharedMesh.GetBlendShapeIndex(map.blendshapeName);
                if (index == -1) 
                {
                    Debug.LogError($"Blendshape not found: {map.blendshapeName}");
                    continue;
                }

                string key = $"{config.skinnedMeshRenderer.GetInstanceID()}|{map.blendshapeName}";
                
                if (!phonemeMappings.ContainsKey(map.phoneme))
                    phonemeMappings[map.phoneme] = new Dictionary<string, float>();
                
                phonemeMappings[map.phoneme][key] = map.targetWeight;

                if (!currentWeights.ContainsKey(key)) 
                {
                    currentWeights[key] = 0f;
                    targetWeights[key] = 0f;
                }
            }
        }
    }

    public void SetBlendshapes(string[] phonemes, float audioLength)
    {
        if (phonemes == null || phonemes.Length == 0)
        {
            if (debugMode) Debug.LogWarning("Received empty phoneme sequence");
            return;
        }

        phonemeQueue = new Queue<string>(phonemes);
        currentPhoneme = phonemeQueue.Dequeue();
        phonemeTimer = transitionSettings.phonemeDuration;
        isProcessing = true;

        if (debugMode) 
            Debug.Log($"Starting phoneme sequence. First: {currentPhoneme}");
    }

    void Update() 
    {
        if (!isProcessing) return;

        phonemeTimer -= Time.deltaTime;
        UpdateWeights();

        if (phonemeTimer <= 0f)
            TransitionToNextPhoneme();
    }

    void UpdateWeights() 
    {
        float t = Time.deltaTime / transitionSettings.transitionTime;
        foreach (var key in new List<string>(currentWeights.Keys))
        {
            currentWeights[key] = Mathf.Lerp(currentWeights[key], targetWeights[key], t);
            ApplyBlendshapeWeight(key, currentWeights[key]);
        }
    }

    void UpdateTargetWeights(string phoneme)
    {
        if (!phonemeMappings.ContainsKey(phoneme)) 
        {
            if (debugMode) Debug.LogWarning($"Phoneme not mapped: {phoneme}");
            return;
        }

        var weights = phonemeMappings[phoneme];
        foreach (var key in new List<string>(currentWeights.Keys))
            targetWeights[key] = weights.TryGetValue(key, out float w) ? w : 0f;
    }

    void TransitionToNextPhoneme() 
    {
        if (phonemeQueue.Count > 0) 
        {
            currentPhoneme = phonemeQueue.Dequeue();
            phonemeTimer = transitionSettings.phonemeDuration;
            UpdateTargetWeights(currentPhoneme);
            
            if (debugMode) 
                Debug.Log($"Transitioning to: {currentPhoneme}");
        }
        else 
        {
            StartCoroutine(SmoothResetWeights());
        }
    }

    IEnumerator SmoothResetWeights()
    {
        isProcessing = false;
        float duration = transitionSettings.transitionTime;
        float elapsed = 0f;
        
        Dictionary<string, float> startWeights = new Dictionary<string, float>(currentWeights);

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            foreach (var key in new List<string>(currentWeights.Keys))
            {
                currentWeights[key] = Mathf.Lerp(startWeights[key], 0f, t);
                ApplyBlendshapeWeight(key, currentWeights[key]);
            }

            yield return null;
        }

        foreach (var key in new List<string>(currentWeights.Keys))
        {
            currentWeights[key] = 0f;
            targetWeights[key] = 0f;
            ApplyBlendshapeWeight(key, 0f);
        }

        if (debugMode) Debug.Log("Phoneme sequence completed");
    }

    void ApplyBlendshapeWeight(string fullKey, float weight) 
    {
        var (renderer, blendshapeName) = ParseBlendshapeKey(fullKey);
        if (renderer == null) return;

        int index = renderer.sharedMesh.GetBlendShapeIndex(blendshapeName);
        if (index != -1)
            renderer.SetBlendShapeWeight(index, weight);
    }

    (SkinnedMeshRenderer, string) ParseBlendshapeKey(string fullKey) 
    {
        string[] parts = fullKey.Split('|');
        if (parts.Length != 2) return (null, null);

        foreach (var config in skinnedMeshRendererConfigs)
            if (config.skinnedMeshRenderer.GetInstanceID().ToString() == parts[0])
                return (config.skinnedMeshRenderer, parts[1]);
        
        return (null, null);
    }
}