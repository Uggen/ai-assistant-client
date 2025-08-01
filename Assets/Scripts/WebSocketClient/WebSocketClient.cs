using UnityEngine;
using WebSocketSharp;
using System;
using System.Collections;
using Newtonsoft.Json;
using UnityEngine.Networking;
using PimDeWitte.UnityMainThreadDispatcher;

public class WebSocketClient : MonoBehaviour
{
    public string serverUri = "ws://localhost:8000/ws";
    public BlendshapeController blendshapeController; //public LipSyncController blendshapeController;
    public AudioSource audioSource;
    
    private WebSocket ws;
    private Coroutine audioRoutine;
    private bool isAudioPlaying;

    void Start()
    {
        Connect();
        if (!audioSource) audioSource = gameObject.AddComponent<AudioSource>();
        EnsureMainThreadDispatcher();
    }

    void EnsureMainThreadDispatcher()
    {
        if (FindObjectOfType<UnityMainThreadDispatcher>() == null)
        {
            new GameObject("MainThreadDispatcher").AddComponent<UnityMainThreadDispatcher>();
        }
    }

    void Connect()
    {
        ws = new WebSocket(serverUri);
        
        ws.OnOpen += (sender, e) => Debug.Log("WebSocket connected");
        ws.OnMessage += HandleMessage;
        ws.OnError += (sender, e) => Debug.LogError($"WebSocket error: {e.Message}");
        ws.OnClose += (sender, e) => Debug.Log($"WebSocket closed: {e.Reason}");

        ws.Connect();
    }

    void HandleMessage(object sender, MessageEventArgs e)
    {
        try
        {
            var data = JsonConvert.DeserializeObject<PhonemeData>(e.Data);
            UnityMainThreadDispatcher.Instance().Enqueue(() => ProcessPhonemeData(data));
        }
        catch (Exception ex)
        {
            Debug.LogError($"JSON error: {ex.Message}\nData: {e.Data}");
        }
    }

    void ProcessPhonemeData(PhonemeData data)
    {
        if (audioRoutine != null) StopCoroutine(audioRoutine);
        audioRoutine = StartCoroutine(LoadAndPlayAudio(data));
    }

    IEnumerator LoadAndPlayAudio(PhonemeData data)
    {
        using (var www = UnityWebRequestMultimedia.GetAudioClip(data.audio_url, AudioType.WAV))
        {
            yield return www.SendWebRequest();
            
            if (www.result == UnityWebRequest.Result.Success)
            {
                var clip = DownloadHandlerAudioClip.GetContent(www);
                audioSource.clip = clip;
                blendshapeController.SetBlendshapes(data.phonemes, data.duration);
                audioSource.PlayDelayed(0.1f);
            }
        }
    }

    void OnDestroy()
    {
        if (ws?.IsAlive == true) ws.Close();
    }
}

[System.Serializable]
public class PhonemeData
{
    public string[] phonemes;
    public string audio_url;
    public float duration;
}