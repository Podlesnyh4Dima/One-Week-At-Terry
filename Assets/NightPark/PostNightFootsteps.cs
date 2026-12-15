using UnityEngine;

internal sealed class PostNightFootsteps
{
    private readonly AudioSource source;
    private readonly AudioClip[] clips;
    private AudioClip lastClip;
    private int nextClip;
    private float distanceToStep = .27f;

    public PostNightFootsteps(AudioSource source, AudioClip[] customClips = null)
    {
        this.source = source;
        clips = customClips == null
            ? Resources.LoadAll<AudioClip>("PostNightFootsteps")
            : (AudioClip[])customClips.Clone();
    }

    public static AudioSource CreateSource(GameObject owner, float volume)
    {
        var source = owner.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.dopplerLevel = 0f;
        source.volume = volume;
        return source;
    }

    public void TrackWalk(CharacterController walker, Vector3 before, float stepDistance = .94f)
    {
        if (!walker.isGrounded) return;
        Vector3 offset = walker.transform.position - before;
        offset.y = 0;
        if (offset.sqrMagnitude <= .000001f) return;
        distanceToStep -= offset.magnitude;
        if (distanceToStep > 0f) return;

        distanceToStep += stepDistance;
        Play();
    }

    public bool Play(float volume = 1f)
    {
        if (!source || clips.Length == 0) return false;
        if (nextClip == 0)
        {
            for (int i = clips.Length - 1; i > 0; i--)
            {
                int other = Random.Range(0, i + 1);
                (clips[i], clips[other]) = (clips[other], clips[i]);
            }
            if (clips.Length > 1 && clips[0] == lastClip)
            {
                int other = Random.Range(1, clips.Length);
                (clips[0], clips[other]) = (clips[other], clips[0]);
            }
        }

        lastClip = clips[nextClip];
        source.PlayOneShot(lastClip, volume);
        nextClip = (nextClip + 1) % clips.Length;
        return true;
    }
}
