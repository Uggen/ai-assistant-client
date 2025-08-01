# Ai assistant 

## Overview 

The AI assistant client is a desktop application of an intelligent assistant capable of processing voice input, addressing large language models, and synthesizing a generated response.

The project is part of a single client-server application whose server is available in the [repository](https://github.com/Uggen/ai-assistant-server).

## Key Features

This application provides the ability to connect via three channels of websocket connection: audio, video and for real-time phoneme transmission.

The key feature of the project is the implementation of BlendshapeController and AudioTraffic.

BlendshapeController is a universal solution for animating lips of any character in Unity, it allows you to add any number of Mesh Renderer and related BlendShapes and allows you to set the required weights for the blendshape.

![Custome BlendshapeController](./images/LipSyncController.png)

AudioTraffic is an intelligent voice processing system that implements:
- Adaptive audio recording with noise threshold detection
- Server-side speech-to-text transcription
- LLM-powered response generation
- Text-to-speech synthesis
- Client-side audio playback

The system automatically switches between **circular buffering** (background recording) and **linear recording** when voice activity is detected.

## 🛠️ How It Works

![Processing cycle](./images/AudioProcessing.png)
