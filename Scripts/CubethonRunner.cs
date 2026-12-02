using Photon.Pun;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(PhotonView))]
[RequireComponent(typeof(Rigidbody))]
public class CubethonRunner : MonoBehaviourPun, IPunObservable
{
    public float forwardSpeed = 9f;
    public float sideSpeed = 9f;
    public float jumpImpulse = 7f;
    public float minX = -6.8f;
    public float maxX = 6.8f;
    Rigidbody body;
    Renderer visuals;
    bool alive = true;
    bool finished;
    float startTime;
    float nextGroundCheck;
    bool canJump;
    Vector3 remotePosition;
    Quaternion remoteRotation;
    int score;
    public int Score => score;
    public bool Finished => finished;
    public bool Alive => alive;
    public bool IsMine => photonView.IsMine;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        visuals = GetComponent<Renderer>();
        remotePosition = transform.position;
        remoteRotation = transform.rotation;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        body.interpolation = RigidbodyInterpolation.Interpolate;
    }

    void Start()
    {
        if (!photonView.IsMine) { body.isKinematic = true; }
        startTime = Time.time;
        int level = CubethonLevels.FromScene(SceneManager.GetActiveScene().name);
        if (level > 0) forwardSpeed = CubethonLevels.Speed(level);
        if (visuals != null)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            material.color = photonView.IsMine ? new Color(.95f,.78f,.20f) : new Color(.26f,.65f,.96f);
            visuals.material = material;
        }
    }

    void FixedUpdate()
    {
        if (!photonView.IsMine || !alive || finished) return;
        float horizontal = Input.GetAxisRaw("Horizontal");
        Vector3 v = body.linearVelocity;
        v.x = horizontal * sideSpeed;
        v.z = forwardSpeed;
        body.linearVelocity = v;
        Vector3 p = body.position;
        p.x = Mathf.Clamp(p.x, minX, maxX);
        body.position = p;
        if (Time.time >= nextGroundCheck)
        {
            canJump = Physics.Raycast(transform.position + Vector3.up*.05f, Vector3.down, .8f);
            nextGroundCheck = Time.time + .06f;
        }
    }

    void Update()
    {
        if (!photonView.IsMine)
        {
            transform.position = Vector3.Lerp(transform.position, remotePosition, Time.deltaTime * 13f);
            transform.rotation = Quaternion.Slerp(transform.rotation, remoteRotation, Time.deltaTime * 13f);
            return;
        }
        if (!alive || finished) return;
        if ((Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow)) && canJump)
        {
            body.AddForce(Vector3.up * jumpImpulse, ForceMode.Impulse);
            canJump = false;
        }
        if (transform.position.y < -4f) Die();
        var config = Resources.Load<CubethonConfig>("CubethonConfig");
        int level = CubethonLevels.FromScene(SceneManager.GetActiveScene().name);
        float finishZ = level > 0 ? CubethonLevels.FinishZ(level) : (config != null ? config.trackLength : 180f);
        if (transform.position.z >= finishZ) Win();
        else if (Time.time - startTime > (level > 0 ? CubethonLevels.TimeLimit(level) : (config != null ? config.matchTimeLimit : 120f))) Die();
        else score = Mathf.Max(score, Mathf.FloorToInt(Mathf.Max(0f, transform.position.z) * 5f));
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!photonView.IsMine || !alive || finished) return;
        if (collision.collider.name.StartsWith("Hazard")) Die();
    }

    void Win()
    {
        if (finished || !alive) return;
        finished = true;
        float seconds = Time.time - startTime;
        score = 1000 + Mathf.Max(0, Mathf.RoundToInt(600f - seconds * 5f));
        body.linearVelocity = Vector3.zero;
        photonView.RPC(nameof(AnnounceResult), RpcTarget.All, PhotonNetwork.LocalPlayer.NickName, score, true);
        if (CubethonSession.Instance != null) CubethonSession.Instance.LocalResult(score, true);
    }

    void Die()
    {
        if (!alive || finished) return;
        alive = false;
        body.linearVelocity = Vector3.zero;
        photonView.RPC(nameof(AnnounceResult), RpcTarget.All, PhotonNetwork.LocalPlayer.NickName, score, false);
        if (CubethonSession.Instance != null) CubethonSession.Instance.LocalResult(score, false);
    }

    [PunRPC]
    void AnnounceResult(string name, int points, bool completed)
    {
        if (CubethonSession.Instance != null)
            CubethonSession.Instance.Announce(name, points, completed);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.position);
            stream.SendNext(transform.rotation);
        }
        else
        {
            remotePosition = (Vector3)stream.ReceiveNext();
            remoteRotation = (Quaternion)stream.ReceiveNext();
        }
    }
}
