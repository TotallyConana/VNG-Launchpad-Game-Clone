using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace AudioSystem
{
    public class SoundManager : PersistentSingleton<SoundManager>
    {
        IObjectPool<SoundEmitter> soundEmitterPool;
        readonly List<SoundEmitter> activeSoundEmitters = new();
        public readonly Dictionary<SoundData, int> Counts = new();

        [SerializeField] SoundEmitter soundEmitterPrefab;
        [SerializeField] bool collectionCheck = true;
        [SerializeField] int defaultCapacity = 10;
        [SerializeField] int maxPoolSize = 100;
        [SerializeField] int maxSoundInstance = 30;
        SoundEmitter currentBGM;
        SoundData currentBGMData;
        Coroutine bgmTransition;
        public float bgmFadeDuration = 1.5f;
        readonly List<SoundEmitter> activeBGMEmitters = new();


        private void Start()
        {
            InitializePool();
        }

        public SoundBuilder CreateSound() => new SoundBuilder(this);

        public bool CanPlaySound(SoundData data)
        {
            bool canPlay = !Counts.TryGetValue(data, out var count) || count < maxSoundInstance;

            if (!canPlay)
            {
                Debug.Log("Blocked sound: count reached max instances (" + maxSoundInstance + ")");
            }
            return canPlay;
        }
        

        public SoundEmitter Get()
        {
            if (soundEmitterPool == null)
            {
                InitializePool();
            }
            return soundEmitterPool.Get();
        }

        public void ReturnToPool(SoundEmitter soundEmitter)
        {
            soundEmitterPool.Release(soundEmitter);
        }

        void OnDestroyPoolObject(SoundEmitter soundEmitter)
        {
            Destroy(soundEmitter.gameObject);
        }

        void OnReturnedToPool(SoundEmitter soundEmitter)
        {
            if (Counts.TryGetValue(soundEmitter.Data, out var count))
            {
                Counts[soundEmitter.Data] -= count > 0 ? 1 : 0;
            }
            soundEmitter.gameObject.SetActive(false);
            activeSoundEmitters.Remove(soundEmitter);
        }

        void OnTakeFromPool(SoundEmitter soundEmitter)
        {
            soundEmitter.gameObject.SetActive(true);
            activeSoundEmitters.Add(soundEmitter);
        }

        SoundEmitter CreateSoundEmitter()
        {
            var SoundEmitter = Instantiate(soundEmitterPrefab);
            SoundEmitter.gameObject.SetActive(false);
            return SoundEmitter;
        }

        void InitializePool()
        {
            soundEmitterPool = new ObjectPool<SoundEmitter>(
                CreateSoundEmitter,
                OnTakeFromPool,
                OnReturnedToPool,
                OnDestroyPoolObject,
                collectionCheck,
                defaultCapacity,
                maxPoolSize);
        }


        public void PlayBGM(SoundData data)
        {
            if (data == null || data == currentBGMData) return;

            currentBGMData = data;

            if (bgmTransition != null)
            {
                StopCoroutine(bgmTransition);
            }

            bgmTransition = StartCoroutine(CrossfadeBGM(data));
        }

        IEnumerator CrossfadeBGM(SoundData newData)
        {
            SoundEmitter newBGM = Get();
            newBGM.Initialize(newData);
            newBGM.transform.position = transform.position;
            newBGM.transform.parent = transform;
            newBGM.Volume = 0f;
            newBGM.Play();
            Counts[newData] = Counts.TryGetValue(newData, out var count) ? count + 1 : 1;

            activeBGMEmitters.Add(newBGM);

            float t = 0f;
            while (t < bgmFadeDuration)
            {
                t += Time.deltaTime;
                float progress = t / bgmFadeDuration;

                newBGM.Volume = Mathf.Lerp(0f, 1f, progress);

                foreach (SoundEmitter emitter in activeBGMEmitters)
                {
                    if (emitter == newBGM) continue;
                    emitter.Volume = Mathf.Lerp(1f, 0f, progress);
                }

                yield return null;
            }

            newBGM.Volume = 1f;

            for (int i = activeBGMEmitters.Count - 1; i >= 0; i--)
            {
                if (activeBGMEmitters[i] != newBGM)
                {
                    activeBGMEmitters[i].Stop();
                    activeBGMEmitters.RemoveAt(i);
                }
            }

            currentBGM = newBGM;
            bgmTransition = null;
        }
    }
}
