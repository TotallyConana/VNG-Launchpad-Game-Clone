using UnityEngine;
using AudioSystem;
using System.Collections.Generic;

public class MusicZone : MonoBehaviour
{
    public List<SoundData> zoneMusic;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            SoundData currentTrack = zoneMusic[Random.Range(0, zoneMusic.Count)];
            SoundManager.Instance.PlayBGM(currentTrack);
        }
    }
}