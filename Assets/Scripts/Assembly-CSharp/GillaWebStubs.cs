#if (UNITY_WEBGL || UNITY_IOS) && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// No LIV here

#if UNITY_WEBGL
public static class Microphone
{
    public static string[] devices { get { return Array.Empty<string>(); } }
    public static bool IsRecording(string device) { return false; }
    public static int GetPosition(string device) { return 0; }
    public static void End(string device) { }
    public static AudioClip Start(string device, bool loop, int seconds, int rate) { return null; }
    public static void GetDeviceCaps(string device, out int least, out int most) { least = 0; most = 0; }
}
#endif

namespace Liv.Lck
{
    using Recorder;

    public enum LckCaptureType { Recording, Streaming }
    public enum LckCameraOrientation { Portrait, Landscape }

    public enum LckError
    {
        ServiceNotCreated = 1,
        ServiceDisposed = 2,
        InvalidDescriptor = 3,
        CameraIdNotFound = 4,
        MonitorIdNotFound = 5,
        MicrophonePermissionDenied = 6,
        CaptureAlreadyStarted = 7,
        NotCurrentlyRecording = 8,
        NotPaused = 9,
        RecordingError = 10,
        PhotoCaptureError = 11,
        CantEditSettingsWhileCapturing = 12,
        NotEnoughStorageSpace = 13,
        FailedToCopyRecordingToGallery = 14,
        FailedToCopyPhotoToGallery = 15,
        UnsupportedGraphicsApi = 16,
        UnsupportedPlatform = 17,
        MicrophoneError = 18,
        StreamerNotImplemented = 19,
        StreamingError = 20,
        EncodingError = 21,
        EchoError = 22,
        UnknownError = 23
    }

    public class LckResult
    {
        public bool Success { get { return false; } }
        public string Message { get { return "not on the web"; } }
        public LckError? Error { get { return LckError.UnsupportedPlatform; } }
    }

    public class LckResult<T> : LckResult
    {
        public T Result { get { return default(T); } }
    }

    public interface ILckService : IDisposable
    {
        event Action<LckResult> OnRecordingStarted;
        event Action<LckResult> OnRecordingStopped;
        event Action<LckResult> OnStreamingStarted;
        event Action<LckResult> OnStreamingStopped;
        event Action<LckResult> OnLowStorageSpace;
        event Action<LckResult<RecordingData>> OnRecordingSaved;
        event Action<LckResult> OnPhotoSaved;
        event Action<LckResult<ILckCamera>> OnActiveCameraSet;
        LckResult StartRecording();
        LckResult StopRecording();
        LckResult StartStreaming();
        LckResult StopStreaming();
        LckResult<TimeSpan> GetRecordingDuration();
        LckResult<TimeSpan> GetStreamDuration();
        LckResult SetTrackFramerate(uint framerate);
        LckResult SetTrackDescriptor(CameraTrackDescriptor cameraTrackDescriptor);
        LckResult SetTrackResolution(CameraResolutionDescriptor cameraResolutionDescriptor);
        LckResult SetTrackBitrate(uint bitrate);
        LckResult SetTrackAudioBitrate(uint audioBitrate);
        LckResult SetCameraOrientation(LckCameraOrientation orientation);
        LckResult SetTrackDescriptor(LckCaptureType captureType, CameraTrackDescriptor cameraTrackDescriptor);
        LckResult<LckCaptureType> GetActiveCaptureType();
        LckResult SetActiveCaptureType(LckCaptureType captureType);
        LckResult SetPreviewActive(bool isActive);
        LckResult<bool> IsRecording();
        LckResult<bool> IsStreaming();
        LckResult<bool> IsCapturing();
        LckResult SetGameAudioCaptureActive(bool isActive);
        LckResult SetMicrophoneCaptureActive(bool isActive);
        LckResult SetActiveCamera(string cameraId, string monitorId = null);
        LckResult<ILckCamera> GetActiveCamera();
        LckResult PreloadDiscreetAudio(AudioClip audioClip, float volume, bool forceReload = false);
        LckResult PlayDiscreetAudioClip(AudioClip audioClip);
        LckResult StopAllDiscreetAudio();
        LckResult CapturePhoto();
    }

    public interface ILckCamera
    {
        string CameraId { get; }
        void ActivateCamera(RenderTexture renderTexture);
        void DeactivateCamera();
        Camera GetCameraComponent();
    }

    public interface ILckMonitor
    {
        string MonitorId { get; }
        void SetRenderTexture(RenderTexture renderTexture);
    }

    public static class LckMediator
    {
        public static void RegisterCamera(ILckCamera camera) { }
        public static void UnregisterCamera(ILckCamera camera) { }
        public static void RegisterMonitor(ILckMonitor monitor) { }
        public static void UnregisterMonitor(ILckMonitor monitor) { }
    }

    public static class LckMonoBehaviourMediator
    {
        public enum ApplicationLifecycleEventType { Quit, Pause, Resume, HMDIdle, HMDActive }
        public static event Action<ApplicationLifecycleEventType> OnApplicationLifecycleEvent { add { } remove { } }
    }

    public static class LckServiceInitializer
    {
        public static void ConfigureServices(DependencyInjection.LckDiContainer container, ILckQualityConfig quality) { }
    }

    [Serializable]
    public struct CameraResolutionDescriptor
    {
        public uint Width;
        public uint Height;
        public CameraResolutionDescriptor(uint width, uint height) { Width = width; Height = height; }
    }

    [Serializable]
    public struct CameraTrackDescriptor
    {
        public CameraResolutionDescriptor CameraResolutionDescriptor;
        public uint Bitrate;
        public uint Framerate;
        public uint AudioBitrate;
        public CameraTrackDescriptor(CameraResolutionDescriptor size, uint bitrate = 5 << 20, uint framerate = 30, uint audioBitrate = 192000)
        {
            CameraResolutionDescriptor = size;
            Bitrate = bitrate;
            Framerate = framerate;
            AudioBitrate = audioBitrate;
        }
    }

    [Serializable]
    public struct QualityOption
    {
        public string Name;
        public bool IsDefault;
        public CameraTrackDescriptor RecordingCameraTrackDescriptor;
        public CameraTrackDescriptor StreamingCameraTrackDescriptor;
        public QualityOption(string name, bool isDefault, CameraTrackDescriptor recording, CameraTrackDescriptor streaming)
        {
            Name = name;
            IsDefault = isDefault;
            RecordingCameraTrackDescriptor = recording;
            StreamingCameraTrackDescriptor = streaming;
        }
    }

    public interface ILckQualityConfig
    {
        List<QualityOption> GetQualityOptionsForSystem();
    }

    public class LckQualityConfig : ScriptableObject, ILckQualityConfig
    {
        public List<QualityOption> GetQualityOptionsForSystem() { return new List<QualityOption>(); }
    }
}

namespace Liv.Lck.Core
{
    public enum CoreError
    {
        InternalError = 0,
        MissingTrackingId = 1,
        InvalidArgument = 2,
        UserNotLoggedIn = 3,
        FailedToCacheCosmetics = 4,
        ServiceUnavailable = 5,
        RateLimiterBackoff = 6,
        LoginAttemptExpired = 7,
        InvalidTrackingId = 8,
        StreamingProviderError = 9,
    }

    public class Result<T>
    {
        public bool IsOk { get { return false; } }
        public string Message { get { return "not on the web"; } }
        public CoreError? Err { get { return CoreError.ServiceUnavailable; } }
        public T Ok { get { return default(T); } }
    }

    public interface ILckCore
    {
        Task<Result<bool>> HasUserConfiguredStreaming();
        Task<Result<bool>> IsUserSubscribed();
        Task<Result<string>> StartLoginAttemptAsync();
        Task<Result<bool>> CheckLoginCompletedAsync();
        Task<Result<float>> GetRemainingBackoffTimeSeconds();
        string GetLastStreamingError();
    }
}

namespace Liv.Lck.Recorder
{
    public struct RecordingData
    {
        public string RecordingFilePath;
        public float RecordingDuration;
    }
}

namespace Liv.Lck.DependencyInjection
{
    public class LckDiContainer
    {
        public static readonly LckDiContainer Instance = new LckDiContainer();
        public bool HasService<T>() { return false; }
        public T GetService<T>() where T : class { return null; }
    }
}

namespace Liv.Lck.Settings
{
    public class LckSettings
    {
        public static readonly LckSettings Instance = new LckSettings();
        public string RecordingAlbumName { get { return ""; } }
        public string RecordingFilenamePrefix { get { return ""; } }
    }
}

namespace Liv.Lck.Utilities
{
    public static class FileUtility { }
}

namespace Liv.NativeGalleryBridge
{
    public static class NativeGallery
    {
        public enum Permission { Denied, Granted, ShouldAsk }
        public delegate void MediaSaveCallback(bool success, string path);
        public static Task<Permission> SaveVideoToGallery(string file, string album, string name, MediaSaveCallback done) { return Task.FromResult(Permission.Denied); }
        public static Task<Permission> SaveImageToGallery(string file, string album, string name, MediaSaveCallback done) { return Task.FromResult(Permission.Denied); }
    }
}
#endif
