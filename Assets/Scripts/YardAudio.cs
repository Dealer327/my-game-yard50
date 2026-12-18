using UnityEngine;

// Distance is measured from the survivor, not the overhead camera.
public sealed class YardAudio : MonoBehaviour
{
    AudioSource wind, effects, voice;
    AudioClip cloth, landing, arcade, click, breath;
    readonly AudioClip[] steps = new AudioClip[5];
    int lastStep;
    float nextVoice;
    float volume = .75f;
    public float Volume
    {
        get => volume;
        set
        {
            volume = Mathf.Clamp01(value);
            wind.volume = volume*.44f;
            effects.volume = voice.volume = volume;
        }
    }

    void Awake()
    {
        AudioSource Channel()
        {
            var channel = gameObject.AddComponent<AudioSource>();
            channel.playOnAwake = false;
            channel.spatialBlend = 0;
            return channel;
        }
        AudioClip Load(string id)
        {
            var clip = Resources.Load<AudioClip>("Yard50/Audio/"+id);
            if (!clip) Debug.LogError("Yard50: missing audio "+id);
            return clip;
        }
        wind = Channel();
        effects = Channel();
        voice = Channel();
        for (int i=0;i<steps.Length;i++) steps[i] = Load("Step"+i);
        cloth = Load("Cloth");
        landing = Load("Landing");
        arcade = Load("Arcade");
        click = Load("Click");
        breath = Load("Breath");
        wind.clip = Load("Birches");
        wind.loop = true;
        Volume = volume;
        wind.Play();
    }

    public void Step(bool fast)
    {
        lastStep = (lastStep+Random.Range(1,steps.Length))%steps.Length;
        effects.PlayOneShot(steps[lastStep],fast ? .58f : .38f);
    }

    public void Lift() => effects.PlayOneShot(cloth,.55f);
    public void Land() => effects.PlayOneShot(landing,.58f);
    public void Pulse() => effects.PlayOneShot(arcade,.58f);
    public void Click() => effects.PlayOneShot(click,.38f);

    public void Nearby(Vector3 position, Vector3 right)
    {
        if (Time.time < nextVoice) return;
        Vector3 delta = position-transform.position;
        if (delta.sqrMagnitude>=144) return;
        nextVoice = Time.time+Random.Range(3.8f,7.5f);
        voice.panStereo = .75f*Vector3.Dot(right,delta.normalized);
        voice.pitch = Random.Range(.76f,1.07f);
        voice.PlayOneShot(breath,.52f*(1-delta.magnitude/12));
    }
}
