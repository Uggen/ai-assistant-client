using UnityEngine;
using System.Collections;
using System.Linq;

[RequireComponent(typeof(AudioSource))]
public class MicrophoneInspectorController : MonoBehaviour
{
    [Header("Microphone Settings")]
    [Tooltip("Enable to see debug messages")]
    [SerializeField] private bool showDebug = true;
    
    [Tooltip("Size of the audio sample window (affects volume responsiveness)")]
    [Range(64, 1024)]
    [SerializeField] private int sampleWindow = 128;
    
    [Header("Device Selection")]
    [Tooltip("Available microphone devices")]
    [SerializeField] private string[] microphoneDevices;
    
    [Tooltip("Selected microphone device index")]
    [SerializeField] private int selectedDeviceIndex = 0;
    
    [Header("Volume Monitoring")]
    [Tooltip("Current microphone volume level (0-1)")]
    [SerializeField, Range(0f, 1f)] 
    private float currentVolume = 0f;
    
    [Tooltip("Peak volume (resets when stops recording)")]
    [SerializeField, Range(0f, 1f)] 
    private float peakVolume = 0f;

    [Space]
    [Tooltip("Is microphone currently recording?")]
    [SerializeField] 
    private bool isRecording = false;

    private AudioSource audioSource;
    private string selectedDevice;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        RefreshMicrophoneList();
    }

    private void Update()
    {
        if (isRecording)
        {
            currentVolume = GetVolumeFromMicrophone();
            
            // Update peak volume
            if (currentVolume > peakVolume)
            {
                peakVolume = currentVolume;
            }
        }
    }

    // Refresh list of available microphones
    private void RefreshMicrophoneList()
    {
        microphoneDevices = Microphone.devices;
        
        if (microphoneDevices.Length > 0)
        {
            selectedDeviceIndex = Mathf.Clamp(selectedDeviceIndex, 0, microphoneDevices.Length - 1);
            selectedDevice = microphoneDevices[selectedDeviceIndex];
            if (showDebug) Debug.Log($"Microphones found: {microphoneDevices.Length}, Selected: {selectedDevice}");
        }
        else
        {
            Debug.LogWarning("No microphone devices found!");
        }
    }

    // Called when selectedDeviceIndex is changed in inspector
    private void OnValidate()
    {
        if (microphoneDevices != null && microphoneDevices.Length > 0)
        {
            selectedDeviceIndex = Mathf.Clamp(selectedDeviceIndex, 0, microphoneDevices.Length - 1);
            selectedDevice = microphoneDevices[selectedDeviceIndex];
            
            // Restart recording if device changed while recording
            if (isRecording && Application.isPlaying)
            {
                StopMicrophone();
                StartMicrophone();
            }
        }
    }

    // Start recording from selected microphone
    [ContextMenu("Start Recording")]
    public void StartMicrophone()
    {
        if (microphoneDevices.Length == 0)
        {
            Debug.LogError("No microphone devices available!");
            return;
        }
        
        audioSource.clip = Microphone.Start(selectedDevice, true, 1, AudioSettings.outputSampleRate);
        
        // Wait until the microphone is initialized
        while (Microphone.GetPosition(selectedDevice) <= 0) { }
        
        audioSource.Play();
        isRecording = true;
        peakVolume = 0f; // Reset peak volume
        if (showDebug) Debug.Log($"Recording started with {selectedDevice}");
    }

    // Stop recording
    [ContextMenu("Stop Recording")]
    public void StopMicrophone()
    {
        if (!isRecording) return;
        
        Microphone.End(selectedDevice);
        audioSource.Stop();
        isRecording = false;
        if (showDebug) Debug.Log("Recording stopped");
    }

    // Get current volume level from microphone
    private float GetVolumeFromMicrophone()
    {
        float levelMax = 0;
        float[] waveData = new float[sampleWindow];
        int micPosition = Microphone.GetPosition(selectedDevice) - (sampleWindow + 1);
        
        if (micPosition < 0) return 0;
        
        audioSource.clip.GetData(waveData, micPosition);
        
        // Getting a peak on the sample window
        for (int i = 0; i < sampleWindow; i++)
        {
            float wavePeak = Mathf.Abs(waveData[i]);
            if (levelMax < wavePeak)
            {
                levelMax = wavePeak;
            }
        }
        
        return levelMax;
    }

    // Refresh microphone list (call from inspector button)
    [ContextMenu("Refresh Microphone List")]
    public void UpdateMicrophoneList()
    {
        RefreshMicrophoneList();
    }
}