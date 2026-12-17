using UnityEngine.Audio;
using System;
using UnityEngine;

namespace AudioSystem
{
    [Serializable]
    public class SoundData
    {
        public AudioClip clip;
        public AudioMixerGroup mixerGroup;
        public bool loop;
        public bool playOnAwake;
    }
}

