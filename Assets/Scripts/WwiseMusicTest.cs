using UnityEngine;

public class WwiseMusicTest : MonoBehaviour
{
    [SerializeField] private AK.Wwise.Event playMusicEvent;
    [SerializeField] private AK.Wwise.State musicState;

    private void Start()
    {
        musicState.SetValue();
        playMusicEvent.Post(gameObject);
    }
}