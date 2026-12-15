using UnityEngine;

internal sealed class ApartmentMovement
{
    private const float WalkSpeed = 2.45f;
    private readonly CharacterController walker;
    private readonly Transform eye;
    private readonly Vector3 standingPosition;
    private readonly PostNightFootsteps footsteps;
    private float yaw, pitch, fallSpeed;

    public ApartmentMovement(CharacterController walker, Camera view, AudioSource footstepAudio = null,
        AudioClip[] customFootsteps = null)
    {
        this.walker = walker;
        eye = view.transform;
        standingPosition = eye.localPosition;
        yaw = walker.transform.eulerAngles.y;
        if (!footstepAudio) footstepAudio = PostNightFootsteps.CreateSource(walker.gameObject, .82f);
        footsteps = new PostNightFootsteps(footstepAudio, customFootsteps);
    }

    public void ReadInput(float delta)
    {
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            yaw += Input.GetAxisRaw("Mouse X") * 3f;
            pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * 3f, -72f, 72f);
        }
        Move(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), delta);
    }

    public void Move(Vector2 input, float delta)
    {
        delta = Mathf.Min(.05f, delta);
        input = Vector2.ClampMagnitude(input, 1);
        walker.transform.rotation = Quaternion.Euler(0, yaw, 0);
        eye.localRotation = Quaternion.Euler(pitch, 0, 0);
        Vector3 direction = walker.transform.TransformDirection(new Vector3(input.x, 0, input.y));
        fallSpeed = walker.isGrounded ? -2 : Mathf.Max(-18, fallSpeed - 16 * delta);
        Vector3 before = walker.transform.position;
        walker.Move((direction * WalkSpeed + Vector3.up * fallSpeed) * delta);
        if (input.sqrMagnitude > 0f) footsteps.TrackWalk(walker, before);
    }

    public void RestoreView()
    {
        eye.localPosition = standingPosition;
        eye.localRotation = Quaternion.Euler(pitch, 0, 0);
    }
}
