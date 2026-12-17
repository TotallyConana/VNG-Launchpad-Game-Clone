using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AudioSystem
{
    public class SoundEmitter : MonoBehaviour
    {
        public SoundData Data { get; private set; }
        AudioSource audioSource;
        Coroutine playingCoroutine;
        private bool isReleased = false;

        public float Volume
        {
            get => audioSource.volume;
            set => audioSource.volume = value;
        }
        void Awake()
        {
            audioSource = gameObject.GetOrAdd<AudioSource>();
        }

        public void Play()
        {
            isReleased = false;
            if (playingCoroutine != null)
            {
                StopCoroutine(playingCoroutine);
            }

            audioSource.Play();
            playingCoroutine = StartCoroutine(WaitForSoundToEnd());
        }

        IEnumerator WaitForSoundToEnd()
        {
            yield return new WaitWhile(() => audioSource.isPlaying);
            if (!isReleased)
            {
                isReleased = true;
                SoundManager.Instance.ReturnToPool(this);
            }
        }

        public void Stop()
        {
            if (playingCoroutine != null)
            {
                StopCoroutine(playingCoroutine);
                playingCoroutine = null;
            }

            if (audioSource.isPlaying)
                audioSource.Stop();

            // Only return to pool once
            if (!isReleased)
            {
                isReleased = true;
                if (SoundManager.Instance != null)
                    SoundManager.Instance.ReturnToPool(this);
            }
        }


        public void Initialize(SoundData data)
        {
            Data = data;
            audioSource.clip = data.clip;
            audioSource.outputAudioMixerGroup = data.mixerGroup;
            audioSource.loop = data.loop;
            audioSource.playOnAwake = data.playOnAwake;
        }

    }

}
