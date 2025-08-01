using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using WebSocketSharp;
using System.Threading;

public class AudioTraffic : MonoBehaviour
{
    // --- Settings ---
    [Header("Recording setting")]
    [Tooltip("Порог громкости для начала записи")]
    [SerializeField] private float Threshold = 0.04f;

    [Tooltip("Частота дискретизации")]
    [SerializeField] private int SampleRate = 16000;

    [Tooltip("Время тишины (сек) для остановки записи")]
    [SerializeField] private float SilenceTimeout = 1.0f;

    [Tooltip("Максимальная длительность записи (сек)")]
    [SerializeField] private int MaxRecordSeconds = 5;

    [Header("Debug mode")]
    [SerializeField] private bool DebugMode = false;

    [Header("WebSoket setting")]
    [Tooltip("Адрес WebSocket сервера")]
    [SerializeField] private string WebSocketUrl = "ws://localhost:8000/ws/audio";

    // --- Состояния ---
    private enum ClientState { Init, Monitoring, Recording, Sending, Waiting }
    private ClientState _state;

    // --- Аудио ---
    private List<float> _audioBuffer = new List<float>();
    private float[] _clipBuffer; // буфер для чтения из AudioClip
    private AudioClip _recordingClip;

    private const int MONITOR_BUFFER_SIZE = 4096; // размер буфера для мониторинга

    // --- Таймеры и позиции ---
    private float _silenceTime = 0f;
    private int _lastSamplePos = 0;

    // --- WebSocket ---
    private WebSocket _ws;
    private Thread _wsThread;

    void Start()
    {
        _state = ClientState.Init;
        InitializeWebSocket();
    }

    void InitializeWebSocket()
    {
        _ws = new WebSocket(WebSocketUrl);

        _ws.OnOpen += (sender, e) =>
        {
            Debug.Log("INFO: WebSocket - connected");
            _state = ClientState.Monitoring;
        };

        _ws.OnMessage += (sender, e) => HandleServerMessage(e.Data);

        _wsThread = new Thread(() =>
        {
            try
            {
                _ws.Connect();
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"ERROR: WebSocket - connection error: {ex.Message}");
            }
        });
        _wsThread.IsBackground = true;
        _wsThread.Start();
    }

    void StartIdleMonitoring()
    {
        Debug.Log("INFO: Microphone - PREPARING MONITORING MODE");
        if (Microphone.IsRecording(null))
        {
            Microphone.End(null);
            Debug.Log("INFO: Microphone - STOPPED (Monitoring Preparation)");
        }

        _audioBuffer.Clear();
        if (DebugMode) Debug.Log("INFO: AudioBuffer - CLEARED");
        AudioConfiguration config = AudioSettings.GetConfiguration();
        config.sampleRate = SampleRate;
        AudioSettings.Reset(config);
        if (DebugMode) Debug.Log("INFO: AudioSettings - SETTED");
        _clipBuffer = new float[MONITOR_BUFFER_SIZE];
        if (DebugMode) Debug.Log("INFO: clipBuffer - INICIALIZED");
        _recordingClip = Microphone.Start(null, true, 1, SampleRate);
        Debug.Log("INFO: Microphone - STARTED");

        if (_recordingClip == null)
        {
            Debug.LogError("ERROR: Failed to start microphone in idle mode.");
            return;
        }

        _lastSamplePos = 0;
        _silenceTime = 0f;
        Debug.Log("INFO: Monitoring - STARTED - loop");
    }

    void StartRecording()
    {
        Microphone.End(null);
        _audioBuffer.Clear();
        _clipBuffer = new float[SampleRate]; // буфер для чтения новых сэмплов (1 секунда)
        _recordingClip = Microphone.Start(null, false, MaxRecordSeconds, SampleRate);
        _lastSamplePos = 0;
        _state = ClientState.Recording;
        Debug.Log("INFO: Recording - STARTED - non-loop");
    }

    void Update()
    {
        if (_state == ClientState.Waiting || _ws == null || !_ws.IsAlive)
            return;

        int position = Microphone.GetPosition(null);
        if (position < 0)
            return;

        switch (_state)
        {
            case ClientState.Monitoring:
                if (!Microphone.IsRecording(null))
                {
                    StartIdleMonitoring();
                }
                else
                {
                    ProcessIdleMonitoring(position);
                }
                break;

            case ClientState.Recording:
                ProcessRecording(position);
                break;
        }
    }

    void HandleServerMessage(string message)
    {
        switch (message)
        {
            case "PROCESSING_STARTED":
                if (DebugMode) Debug.Log("INFO: Server - started processing");
                _audioBuffer.Clear();
                break;

            case "PROCESSING_FINISHED":
                if (DebugMode) Debug.Log("INFO: Server - Received PROCESSING_FINISHED. Switching to Monitoring.");
                _audioBuffer.Clear();
                _state = ClientState.Monitoring;
                if (DebugMode) Debug.Log($"INFO: New state: {_state}");
                break;

            default:
                Debug.Log($"INFO: Server - recive message: {message}");
                break;
        }
    }

    void ProcessIdleMonitoring(int position)
    {
        // В Idle режиме микрофон циклический, длина 1 секунда
        // Считываем буфер с позиции 0 (всегда 1 секунда)
        if (_recordingClip == null)
            return;

        // if (position < MONITOR_BUFFER_SIZE)
        //     return; // ждем накопления достаточного количества данных

        _recordingClip.GetData(_clipBuffer, 0);
        float rms = CalculateRMS(_clipBuffer);

        if (rms > Threshold)
        {
            StartRecording();
        }
    }

    void ProcessRecording(int position)
    {
        if (_recordingClip == null)
            return;

        int clipSamples = _recordingClip.samples;

        // Количество сэмплов между последним чтением и текущей позицией
        int samplesToRead = (position - _lastSamplePos + clipSamples) % clipSamples;

        if (samplesToRead <= 0)
            return;

        // Проверяем, чтобы не выходить за границы буфера и клипа
        if (samplesToRead > _clipBuffer.Length)
            samplesToRead = _clipBuffer.Length;

        // Проверяем, чтобы не выходить за конец аудиоклипа
        if (_lastSamplePos + samplesToRead > clipSamples)
        {
            // Если выход за пределы, читаем по частям (с конца и с начала)
            int firstPart = clipSamples - _lastSamplePos;
            int secondPart = samplesToRead - firstPart;

            float[] tempBuffer = new float[samplesToRead];

            _recordingClip.GetData(tempBuffer, _lastSamplePos);
            if (secondPart > 0)
            {
                _recordingClip.GetData(tempBuffer, 0);
            }

            _audioBuffer.AddRange(tempBuffer);
        }
        else
        {
            // Читаем напрямую
            if (_clipBuffer.Length < samplesToRead)
                _clipBuffer = new float[samplesToRead];

            _recordingClip.GetData(_clipBuffer, _lastSamplePos);
            _audioBuffer.AddRange(new System.ArraySegment<float>(_clipBuffer, 0, samplesToRead));
        }

        _lastSamplePos = position;

        // Вычисляем RMS по новым сэмплам (только по прочитанным)
        float rms = CalculateRMS(_clipBuffer, samplesToRead);
        if (DebugMode) Debug.Log($"INFO: RMS: {rms} - Threshold: {Threshold}");

        if (rms < Threshold)
        {
            _silenceTime += Time.deltaTime;
            if (DebugMode) Debug.Log($"INFO: SilenceTime: {_silenceTime} - SilenceTimeout: {SilenceTimeout}");
            if (DebugMode) Debug.Log($"INFO: ProcessRecording called at time {Time.deltaTime}");
            if (_silenceTime >= SilenceTimeout)
            {
                StopRecordingAndSend();
            }
        }
        else
        {
            _silenceTime = 0f;
        }

        if (_audioBuffer.Count >= SampleRate * MaxRecordSeconds)
        {
            StopRecordingAndSend();
        }
    }

    void StopRecordingAndSend()
    {
        Microphone.End(null);
        _state = ClientState.Sending;
        Debug.Log("INFO: Recording - STOPPED \n INFO: Sending - audio data");
        StartCoroutine(SendAudioData());
    }

    void ReturnToIdleMonitoring()
    {
        StartIdleMonitoring();
        Debug.Log("INFO: Audio - returning to idle monitoring");
    }

    IEnumerator SendAudioData()
    {
        if (_audioBuffer.Count == 0)
        {
            Debug.LogWarning("WARNING: Audio buffer is empty, nothing to send.");
            _state = ClientState.Monitoring;
            yield break;
        }

        // Конвертация float в 16-bit PCM
        byte[] pcmBytes = new byte[_audioBuffer.Count * 2];
        for (int i = 0; i < _audioBuffer.Count; i++)
        {
            short value = (short)(Mathf.Clamp(_audioBuffer[i], -1f, 1f) * short.MaxValue);
            pcmBytes[i * 2] = (byte)(value & 0xFF);
            pcmBytes[i * 2 + 1] = (byte)((value >> 8) & 0xFF);
        }

        if (_ws != null && _ws.IsAlive)
        {
            try
            {
                _ws.Send(pcmBytes);
                if (DebugMode) Debug.Log($"INFO: Sent {pcmBytes.Length} bytes");
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"ERROR: Error sending data via WebSocket: {ex.Message}");
            }
        }
        else
        {
            Debug.LogError("INFO: WebSocket - is not connected.");
        }

        _state = ClientState.Waiting;
        yield return null;
    }

    void OnDestroy()
    {
        if (_ws != null)
        {
            _ws.Close();
            _ws = null;
        }

        if (_wsThread != null && _wsThread.IsAlive)
        {
            try
            {
                _wsThread.Abort();
            }
            catch { }
            _wsThread = null;
        }

        Microphone.End(null);
    }

    float CalculateRMS(float[] buffer, int length = -1)
    {
        if (length < 0) length = buffer.Length;
        float sum = 0f;
        for (int i = 0; i < length; i++)
        {
            sum += buffer[i] * buffer[i];
        }
        return Mathf.Sqrt(sum / length);
    }
}
