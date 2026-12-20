/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

// Written with love by kingofnetflix </3
// For anyone else snooping in this class hoping to use it, you need to make sure that your recorder source type is a Factory and that the Factory is a new instance of this class.
// You may use VoiceManager.Get()
using Photon.Voice;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace iiMenu.Managers
{
    public class VoiceManager : IAudioReader<float>
    {
        private int samplingRate = 24000;
        private int outputRate = 24000;
        private float gain = 1;
        private float pitch = 1f;

        private readonly int loopLength;
        private string currentDevice;
        public AudioClip microphoneClip;
        private int lastSamplePosition;
        private float step = 1f;
        private double nextFrame;

        private volatile string error;

        private float[] tempBuffer;
        private float resample;
        public sealed class Clip
        {
            public Guid Id { get; set; }
            public AudioClip Source { get; set; }
            public float[] Samples;
            public float Position;
            public float Step;
            public bool MuteMicrophone;
            public float Volume = 1f;
        }

        private float soundboardVolume = 1f;
        public float SoundboardVolume
        {
            get => soundboardVolume;
            set => soundboardVolume = Mathf.Clamp(value, 0f, 2f);
        }
        public bool HighQualityMode { get; set; } = true;

        private readonly List<Clip> audioClips = new List<Clip>();

        private bool muteMicrophone;

        public VoiceManager(int loopLength = 1, string device = null)
        {
            this.loopLength = loopLength;
            try
            {
                if (GorillaTagger.Instance?.myRecorder != null)
                {
                    int recRate = (int)GorillaTagger.Instance.myRecorder.SamplingRate;
                    if (recRate > 0)
                    {
                        samplingRate = recRate;
                        outputRate = recRate;
                    }
                }
            }
            catch (Exception ex) { LogManager.LogWarning("Could not read the recorder sample rate. " + ex); }
            StartRecording(device);
        }

        /// <summary>
        /// A read-only list of AudioClips currently playing
        /// </summary>
        public IReadOnlyList<Clip> AudioClips => audioClips.AsReadOnly();

        /// <summary>
        /// Gets or sets the microphone's recording status. This does not stop the pushed AudioClip from playing.
        /// </summary>
        public bool MuteMicrophone
        {
            get { return muteMicrophone; }
            set { muteMicrophone = value; }
        }

        /// <summary>
        /// Gets or sets the microphone sampling rate. Setting a value restarts the microphone.
        /// </summary>
        public int SamplingRate
        {
            get { return samplingRate; }
            set { samplingRate = value; RestartMicrophone(); }
        }

        /// <summary>
        /// Gets or sets the output rate used for AudioClip samples.
        /// </summary>
        public int OutputRate
        {
            get { return outputRate; }
            set { outputRate = value; RestartMicrophone(); }
        }

        /// <summary>
        /// Gets or sets the microphone gain multiplier.
        /// </summary>
        public float Gain
        {
            get { return gain; }
            set { gain = value; }
        }

        /// <summary>
        /// Gets or sets the pitch. Lowest possible value can be 0.1f.
        /// </summary>
        public float Pitch
        {
            get => pitch;
            set => pitch = Mathf.Max(0.1f, value);
        }

        /// <summary>
        /// A list of post processers that can be used to edit the buffer after all the audio data is compiled.
        /// </summary>
        public readonly Dictionary<string, Action<float[]>> PostProcessors = new Dictionary<string, Action<float[]>>();

        /// <summary>
        /// Gets or sets the decision on if the post processing should affect the applied Audio Clip or not.
        /// </summary>
        public bool PostProcessClip { get; set; }

        public int Channels => 1;
        public string Error => OutputRate > 0 ? null : "Invalid voice output rate.";
        public string CaptureError => error;
        public string CurrentDevice => currentDevice;

        public static VoiceManager Instance { get; private set; }

        /// <summary>
        /// Returns a valid VoiceManager instance. If the Instance variable is null, it will create a new VoiceManager.
        /// </summary>
        /// <param name="loopLength">Length (in seconds) of the looping mic buffer, handled by Unity when the microphone is started, only used if the instance is null.</param>
        /// <param name="device">The microphone device to be used in recording, if the instance is null.</param>
        /// <returns></returns>
        public static VoiceManager Get(int loopLength = 1, string device = null)
        {
            return Instance ??= new VoiceManager(loopLength, device);
        }

        /// <summary>
        /// Starts the microphone recording.
        /// </summary>
        /// <param name="device"> Microphone device name to be used. If empty, the default microphone is selected.</param>
        public bool StartRecording(string device = null)
        {
            error = null;
            microphoneClip = null;
            lastSamplePosition = 0;
            step = samplingRate / (float)OutputRate;
            try
            {
                var devices = Microphone.devices;
                if (devices.Length == 0)
                    throw new InvalidOperationException("No microphone devices found");
                currentDevice = string.IsNullOrEmpty(device) ? devices[0] : device;
                if (Microphone.IsRecording(currentDevice))
                    Microphone.End(currentDevice);
                microphoneClip = Microphone.Start(currentDevice, true, loopLength, samplingRate);
                if (microphoneClip != null) return true;
                error = "Microphone capture did not start on " + currentDevice;
            }
            catch (Exception ex) { error = "Could not start microphone capture"; LogManager.LogError(error + ". " + ex); }
            LogManager.LogWarning(error);
            return false;
        }

        /// <summary>
        /// Stops the microphone recording.
        /// </summary>
        public bool StopRecording()
        {
            if (!string.IsNullOrEmpty(currentDevice) && Microphone.IsRecording(currentDevice))
                Microphone.End(currentDevice);

            microphoneClip = null;
            lastSamplePosition = 0;
            return true;
        }

        /// <summary>
        /// Switches the microphone device and restarts recording.
        /// </summary>
        /// <param name="device">Microphone device name to be used.</param>
        public bool SwitchMicrophone(string device)
            => StopRecording() && StartRecording(device);

        /// <summary>
        /// Restarts the microphone using the current device, or the default if none is set.
        /// </summary>
        public bool RestartMicrophone()
            => StopRecording() && StartRecording(currentDevice);

        /// <summary>
        /// Pushes an <see cref="UnityEngine.AudioClip"/> into the output stream.
        /// </summary>
        /// <param name="clip"><see cref="UnityEngine.AudioClip"/> to play.</param>
        /// <param name="disableMicrophone">Whether to mute the microphone while the clip plays.</param>
        /// <returns><see cref="System.Guid"/></returns>
        public Guid AudioClip(AudioClip clip, bool disableMicrophone = false, float volume = 1f)
        {
            if (clip == null)
                return Guid.Empty;

            volume = Mathf.Clamp(volume, 0f, 2f);

            if (clip.frequency != OutputRate)
                clip = Resample(clip, OutputRate);

            int channels = clip.channels;
            float[] raw = new float[clip.samples * channels];
            if (raw.Length == 0 || !clip.GetData(raw, 0)) return Guid.Empty;

            float[] mono = new float[clip.samples];
            if (channels == 1)
            {
                for (int i = 0; i < clip.samples; i++)
                    mono[i] = raw[i];
            }
            else
            {
                for (int i = 0; i < clip.samples; i++)
                {
                    float sum = 0f;
                    int baseIndex = i * channels;
                    for (int c = 0; c < channels; c++)
                        sum += raw[baseIndex + c];
                    mono[i] = sum / channels;
                }
            }

            float peak = 0f;
            for (int i = 0; i < mono.Length; i++)
                peak = Mathf.Max(peak, Mathf.Abs(mono[i]));
            if (peak > 0.98f && peak > 0f)
            {
                float scale = 0.98f / peak;
                for (int i = 0; i < mono.Length; i++)
                    mono[i] *= scale;
            }

            var id = Guid.NewGuid();
            audioClips.Add(new Clip
            {
                Id = id,
                Source = clip,
                Samples = mono,
                Position = 0f,
                Step = clip.frequency / (float)OutputRate,
                MuteMicrophone = disableMicrophone,
                Volume = volume
            });

            return id;
        }

        /// <summary>
        /// Resamples the given <see cref="UnityEngine.AudioClip"/> to the specified sample rate.
        /// </summary>
        /// <param name="source">The <see cref="UnityEngine.AudioClip"/> to be resampled.</param>
        /// <param name="targetSampleRate">The desired sample rate for the resulting audio clip.</param>
        /// <returns>A new <see cref="UnityEngine.AudioClip"/> containing the resampled audio data.</returns>

        // this is pretty heavy, but the only fix I could think of for making clip length consistent.
        public static AudioClip Resample(AudioClip source, int sampleRate)
        {
            if (source == null || source.frequency == sampleRate)
                return source;

            int channels = source.channels;
            int sourceSamples = source.samples;

            float[] sourceData = new float[sourceSamples * channels];
            if (!source.GetData(sourceData, 0)) throw new InvalidOperationException("Cannot read audio for resampling.");

            int targetSamples = Mathf.CeilToInt(source.length * sampleRate);
            float[] targetData = new float[targetSamples * channels];

            float ratio = (float)(sourceSamples - 1) / (targetSamples - 1);

            for (int i = 0; i < targetSamples; i++)
            {
                float srcIndex = i * ratio;
                int index = Mathf.FloorToInt(srcIndex);
                int next = Mathf.Min(index + 1, sourceSamples - 1);
                float t = srcIndex - index;

                for (int c = 0; c < channels; c++)
                    targetData[i * channels + c] = Mathf.Lerp(sourceData[index * channels + c], sourceData[next * channels + c], t);
            }

            var resampled = UnityEngine.AudioClip.Create(
                source.name,
                targetSamples,
                channels,
                sampleRate,
                false
            );

            if (!resampled.SetData(targetData, 0)) throw new InvalidOperationException("Cannot write resampled audio.");
            return resampled;
        }

        /// <summary>
        /// Stops the specified <see cref="UnityEngine.AudioClip"/> from playing.
        /// </summary>
        /// <param name="id">The GUID of the <see cref="UnityEngine.AudioClip"/> to stop.</param>
        public bool StopAudioClip(Guid id)
        {
            int index = audioClips.FindIndex(c => c.Id == id);
            if (index == -1) return false;

            audioClips.RemoveAt(index);
            return true;
        }


        /// <summary>
        /// Stops all the currently playing audio clips.
        /// </summary>
        public void StopAudioClips() =>
            audioClips.Clear();

        /// <summary>
        /// Used to pull the next chunk of audio samples.
        /// </summary>

        // this is automatically called by photon
        public bool Read(float[] buffer)
        {
            if (buffer.Length == 0) return false;
            if (OutputRate <= 0) return false;
            int samples = Mathf.CeilToInt(buffer.Length * step);
            bool captured = false;
            if (tempBuffer == null || tempBuffer.Length != samples)
                tempBuffer = new float[samples];

            if (microphoneClip != null && !string.IsNullOrEmpty(currentDevice))
            {
                try
                {
                    int pos = Microphone.GetPosition(currentDevice);
                    int capacity = microphoneClip.samples;
                    int available = (pos - lastSamplePosition + capacity) % capacity;
                    if (pos >= 0 && available >= samples)
                    {
                        captured = microphoneClip.GetData(tempBuffer, lastSamplePosition);
                        lastSamplePosition = (lastSamplePosition + samples) % capacity;
                        error = captured ? null : "Cannot read microphone samples.";
                    }
                    else if (pos < 0) error = "Microphone capture stopped.";
                }
                catch (Exception ex)
                {
                    if (error != "Could not read the microphone")
                        LogManager.LogError("Could not read the microphone. " + ex);
                    error = "Could not read the microphone";
                }
            }

            double now = (double)System.Diagnostics.Stopwatch.GetTimestamp() / System.Diagnostics.Stopwatch.Frequency;
            double duration = (double)buffer.Length / OutputRate;
            if (!captured)
            {
                if (audioClips.Count == 0 || now < nextFrame) return false;
                Array.Clear(tempBuffer, 0, samples);
                nextFrame = (nextFrame < now - duration ? now : nextFrame) + duration;
            }
            else nextFrame = now + duration;

            bool anyClipMutes = false;
            for (int j = 0; j < audioClips.Count; j++)
            {
                if (audioClips[j].MuteMicrophone)
                {
                    anyClipMutes = true;
                    break;
                }
            }

            float[] microphoneBuffer = new float[buffer.Length];
            for (int i = 0; i < buffer.Length; i++)
            {
                float microphoneSample = 0;
                if (!muteMicrophone && !anyClipMutes)
                {
                    int index = (int)resample;
                    int nextIndex = index + 1;
                    if (index >= tempBuffer.Length) { resample = 0f; index = 0; nextIndex = 1; }
                    if (nextIndex >= tempBuffer.Length) nextIndex = 0;

                    microphoneSample = Mathf.Lerp(tempBuffer[index], tempBuffer[nextIndex], resample - index);

                    resample += step * pitch;
                    if (resample >= tempBuffer.Length) resample = 0f;
                }

                microphoneBuffer[i] = microphoneSample * gain;
            }

            if (!PostProcessClip)
            {
                foreach (var postProcess in PostProcessors.Values)
                    postProcess?.Invoke(microphoneBuffer);
            }

            for (int i = 0; i < buffer.Length; i++)
            {
                float pushed = NextAudioClipSample();
                float mixed = microphoneBuffer[i] + pushed;
                if (float.IsNaN(mixed) || float.IsInfinity(mixed)) mixed = 0f;
                buffer[i] = Mathf.Clamp(mixed, -1f, 1f);
            }

            if (PostProcessClip)
            {
                foreach (var postProcess in PostProcessors.Values)
                    postProcess?.Invoke(buffer);
            }

            return true;
        }


        /// <summary>
        /// Returns the next sample from the pushed audio buffer each time the Read() function is called.
        /// </summary>
        private float NextAudioClipSample()
        {
            if (audioClips.Count == 0)
                return 0f;

            float mixed = 0f;
            float master = soundboardVolume;

            for (int i = audioClips.Count - 1; i >= 0; i--)
            {
                var clip = audioClips[i];

                int index = (int)clip.Position;

                if (index >= clip.Samples.Length)
                {
                    audioClips.RemoveAt(i);
                    continue;
                }

                float sample;
                int nextIndex = index + 1;
                if (nextIndex >= clip.Samples.Length)
                {
                    sample = clip.Samples[index];
                    audioClips.RemoveAt(i);
                }
                else
                {
                    float frac = clip.Position - index;
                    sample = Mathf.Lerp(clip.Samples[index], clip.Samples[nextIndex], frac);
                    clip.Position += clip.Step;
                }

                sample *= clip.Volume * master;

                if (HighQualityMode)
                {
                    float abs = Mathf.Abs(sample);
                    if (abs > 1f)
                        sample = Mathf.Sign(sample) * (1f - 1f / (1f + abs));
                }

                mixed += sample;
                if (i >= 0 && nextIndex < clip.Samples.Length)
                    continue;
            }

            if (HighQualityMode)
            {
                if (mixed > 1f) mixed = 1f - 1f / (1f + mixed);
                else if (mixed < -1f) mixed = -1f + 1f / (1f - mixed);
            }
            else
            {
                mixed = Mathf.Clamp(mixed, -1f, 1f);
            }
            if (float.IsNaN(mixed) || float.IsInfinity(mixed)) mixed = 0f;
            return mixed;
        }

        public void Dispose()
        {
            StopRecording();
            Instance = null;
        }  
    }
}