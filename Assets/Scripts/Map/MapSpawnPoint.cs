using UnityEngine;

// 다른 구역에서 넘어왔을 때 플레이어가 나타날 자리. 포탈의 Target Spawn과 이름(Id)이 같으면 여기로 옮긴다.
// 씬을 바로 플레이했을 때는 플레이어를 옮기지 않는다(씬에 놓인 자리에서 시작). 단, Default Arrival을 켠 지점은 예외.
// 도착 지점을 포탈 범위 안에 두면 도착하자마자 다시 넘어가니 조금 떨어뜨려 둔다.
[DefaultExecutionOrder(-100)] // 카메라(FollowCamera2D)가 Awake에서 플레이어 위치를 잡기 전에 옮긴다
public class MapSpawnPoint : MonoBehaviour
{
    // 포탈이 씬을 넘기기 직전에 정해 둔다
    public static string NextSpawn;

    // 이번 씬 열기에서 이름이 맞는 도착 지점으로 이미 옮겼으면, 기본 도착 지점은 움직이지 않는다
    private static int matchedFrame = -1;

    [SerializeField] private string id = "Start";
    [Tooltip("켜면: 포탈을 거치지 않고 이 씬에 들어왔을 때(로비 스토리 버튼, 씬 바로 Play 등) 플레이어를 여기로 옮긴다.\n" +
             "챕터 묶음(Ch2 등, ShowWhen) 안에 두면 그 챕터일 때만 시작 자리가 된다. 한 씬에 켜진 것이 하나만 있게 한다")]
    [SerializeField] private bool defaultArrival = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        NextSpawn = null;
        matchedFrame = -1;
    }

    private void Awake()
    {
        if (!string.IsNullOrEmpty(NextSpawn))
        {
            if (NextSpawn != id) return;
            NextSpawn = null;
            matchedFrame = Time.frameCount;
            MovePlayerHere();
            return;
        }
        if (defaultArrival && matchedFrame != Time.frameCount) MovePlayerHere();
    }

    private void MovePlayerHere()
    {
        var player = FindAnyObjectByType<PlayerController2D>();
        if (!player) return;
        player.transform.position = transform.position;
        if (player.TryGetComponent(out Rigidbody2D body))
        {
            body.position = transform.position;
            body.linearVelocity = Vector2.zero;
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = defaultArrival ? new Color(0.2f, 1f, 0.6f) : new Color(1f, 0.8f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, 0.3f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 0.8f);
    }
}
