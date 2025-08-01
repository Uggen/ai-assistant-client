using UnityEngine;
using UnityEngine.UI;
using NativeWebSocket;
using System.Threading.Tasks;
using System;

public class WebCamController : MonoBehaviour
{
    private WebCamTexture webCamTexture;
    public Renderer displayRenderer; 
    public RawImage displayImage;    

    //ws
    private WebSocket ws;

    [SerializeField] private float sendInterval = 0.1f;
    private float lastSendTime;

    async void Start()
    {
        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Debug.LogError("Нет доступных камер!");
            return;
        }

        string cameraName = devices[0].name; 
        webCamTexture = new WebCamTexture(cameraName);

        if (displayRenderer != null)
        {
            displayRenderer.material.mainTexture = webCamTexture;
        }
        else if (displayImage != null)
        {
            displayImage.texture = webCamTexture;
        }

        webCamTexture.Play();
        // Debug.Log("Состояние камеры в WebCamController: " + webCamTexture.isPlaying);

        ws = new WebSocket("ws://localhost:8000/video");
        
        ws.OnOpen += () => Debug.Log("Video-WebSocket connected");
        ws.OnError += (e) => Debug.LogError("Video-WebSocket Error: " + e);
        ws.OnClose += (e) => Debug.Log("Video-WebSocket Closed: " + e);
        
        await ws.Connect();
    }

     void Update()
    {
        // Debug.Log($"Update. Камера активна: {webCamTexture.isPlaying}, WebSocket открыт: {ws?.State == WebSocketState.Open}");
        if (Time.time - lastSendTime >= sendInterval && webCamTexture.isPlaying && ws?.State == WebSocketState.Open)
        {
            // Debug.Log("Попытка отправить кадр...");
            SendFrame();
            lastSendTime = Time.time;
        }
    }

    private async void SendFrame()
    {
        Texture2D frame = new Texture2D(webCamTexture.width, webCamTexture.height);
        frame.SetPixels(webCamTexture.GetPixels());
        frame.Apply();

        try 
        {
            byte[] jpegData = ImageConversion.EncodeToJPG(frame, quality: 50);
            var task = ws.Send(jpegData);
            if (await Task.WhenAny(task, Task.Delay(3000)) != task)
            {
                return;
            }
            Destroy(frame);
            // Debug.Log("Кадр отправлен успешно");
        }
        catch (Exception e)
        {
            Debug.LogError($"Ошибка отправки: {e}");
        }
    }

    async void OnDestroy()
    {
        if (webCamTexture != null) webCamTexture.Stop();
        if (ws != null) await ws.Close();
    }
}