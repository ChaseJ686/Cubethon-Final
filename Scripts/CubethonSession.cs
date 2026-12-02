using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using UnityEngine.SceneManagement;
using ExitGames.Client.Photon;

// Uses IMGUI so no EventSystem, TMP or UI hookups are required.
public class CubethonSession : MonoBehaviourPunCallbacks
{
    public static CubethonSession Instance { get; private set; }
    string loginName = "";
    string loginPassword = "";
    string email = "";
    string roomName = "CubethonRoom";
    string info = "";
    string announcement = "";
    bool started;
    bool spawned;
    int cumulativeScore;
    bool reportedResult;
    int level => CubethonLevels.FromScene(SceneManager.GetActiveScene().name);
    CubethonRunner localRunner;
    GUIStyle header, text, button;
    Vector2 scroll;
    bool showLeaderboard = true;
    bool isMenu => SceneManager.GetActiveScene().name == "CubethonMenu";

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        PhotonNetwork.AutomaticallySyncScene = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (CubethonAccount.Instance == null)
            new GameObject("CubethonAccount").AddComponent<CubethonAccount>();
    }

    void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (CubethonLevels.FromScene(scene.name) > 0)
        {
            spawned = false;
            reportedResult = false;
            localRunner = null;
        }
    }

    void Update()
    {
        if (!isMenu && localRunner != null && Camera.main != null)
{
    var cam = Camera.main.transform;
    var player = localRunner.transform.position;

    Vector3 targetPosition = new Vector3(
        player.x * 0.35f,
        player.y + 9f,
        player.z - 14f
    );

    cam.position = Vector3.Lerp(
        cam.position,
        targetPosition,
        Time.deltaTime * 3.5f
    );

    Quaternion targetRotation = Quaternion.Euler(30f, 0f, 0f);

    cam.rotation = Quaternion.Slerp(
        cam.rotation,
        targetRotation,
        Time.deltaTime * 4f
    );
}
        if (level > 0 && PhotonNetwork.InRoom && !spawned)
        {
            spawned = true;
            // Each player instantiates their own network object; PUN synchronizes it to room members.
            Vector3 location = new Vector3(((PhotonNetwork.LocalPlayer.ActorNumber - 1) % 3 - 1) * 3f, 1.2f, 2f);
            GameObject obj = PhotonNetwork.Instantiate("CubethonRunner", location, Quaternion.identity);
            localRunner = obj.GetComponent<CubethonRunner>();
        }
    }

    void Connect()
    {
        if (!CubethonAccount.Instance.LoggedIn) { info = "Sign in to PlayFab first."; return; }
        PhotonNetwork.NickName = CubethonAccount.Instance.DisplayName;
        info = "Connecting to Photon...";
        if (!PhotonNetwork.IsConnected) PhotonNetwork.ConnectUsingSettings();
        else info = "Connected. Create or join a room.";
    }

    public override void OnConnectedToMaster() { info = "Connected to Photon. Create or join a room."; }
    public override void OnDisconnected(DisconnectCause cause) { info = "Photon disconnected: " + cause; }
    public override void OnCreateRoomFailed(short code, string message) { info = "Create failed: " + message; }
    public override void OnJoinRoomFailed(short code, string message) { info = "Join failed: " + message; }
    public override void OnJoinedRoom() { info = "Room joined: " + PhotonNetwork.CurrentRoom.Name; }
    public override void OnLeftRoom() { info = "Left room."; spawned = false; started = false; localRunner = null; cumulativeScore = 0; reportedResult = false; }
    public override void OnMasterClientSwitched(Player newMasterClient) { info = "New host: " + newMasterClient.NickName; }

    void StartRace()
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom) return;
        PhotonNetwork.CurrentRoom.IsOpen = false;
        started = true;
        cumulativeScore = 0;
        PhotonNetwork.LoadLevel(CubethonLevels.Scene(1));
    }

    public void LocalResult(int points, bool won)
    {
        if (reportedResult) return;
        reportedResult = true;
        cumulativeScore += points;
        if (PhotonNetwork.InRoom)
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { "CubethonLevelDone", level } });
        // One leaderboard entry per full six-level run, using accumulated points.
        if (level == CubethonLevels.Count && CubethonAccount.Instance != null)
            CubethonAccount.Instance.SubmitScore(cumulativeScore);
    }

    bool EveryoneFinished()
    {
        if (!PhotonNetwork.InRoom) return false;
        foreach (Player player in PhotonNetwork.PlayerList)
        {
            if (!player.CustomProperties.ContainsKey("CubethonLevelDone") ||
                !(player.CustomProperties["CubethonLevelDone"] is int) ||
                (int)player.CustomProperties["CubethonLevelDone"] != level)
                return false;
        }
        return true;
    }

    public void Announce(string name, int score, bool won)
    {
        announcement = name + (won ? " FINISHED! " : " crashed! ") + "Score: " + score;
    }

    void OnGUI()
    {
        GUI.skin.label.fontSize = 17;
        GUI.skin.button.fontSize = 18;
        GUI.skin.textField.fontSize = 18;
        GUI.skin.box.fontSize = 16;
        int w = Mathf.Min(520, Screen.width - 30);
        Rect panel = isMenu ? new Rect((Screen.width - w)/2f, 24, w, Screen.height-40) : new Rect(12, 12, 330, 245);
        GUILayout.BeginArea(panel, GUI.skin.box);
        GUILayout.Label(isMenu ? "CUBETHON | MULTIPLAYER FINAL" : "CUBETHON RACE");
        if (isMenu) DrawMenu(); else DrawRace();
        GUILayout.EndArea();
        if (!isMenu && showLeaderboard)
        {
            GUILayout.BeginArea(new Rect(Screen.width-285,12,275,300), GUI.skin.box);
            GUILayout.Label(CubethonAccount.Instance != null ? CubethonAccount.Instance.Leaderboard : "");
            GUILayout.EndArea();
        }
    }

    void DrawMenu()
    {
        var account = CubethonAccount.Instance;
        if (account == null) return;
        GUILayout.Label("SIX LEVELS: First Steps to Final Gauntlet");
        GUILayout.Label("PLAYFAB ACCOUNT");
        if (!account.LoggedIn)
        {
            GUILayout.Label("Username (or email to log in)");
            loginName = GUILayout.TextField(loginName, 80);
            GUILayout.Label("Email (required for registration)");
            email = GUILayout.TextField(email, 120);
            GUILayout.Label("Password");
            loginPassword = GUILayout.PasswordField(loginPassword, '*', 100);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Register")) account.Register(loginName, email, loginPassword);
            if (GUILayout.Button("Log In")) account.Login(loginName, loginPassword);
            GUILayout.EndHorizontal();
        }
        GUILayout.Label(account.Status);
        if (account.LoggedIn)
        {
            if (!PhotonNetwork.IsConnected && GUILayout.Button("Connect Photon")) Connect();
            if (PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InRoom)
            {
                GUILayout.Label("Room name"); roomName = GUILayout.TextField(roomName, 64);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Create Room")) PhotonNetwork.CreateRoom(roomName, new RoomOptions{MaxPlayers=4});
                if (GUILayout.Button("Join Room")) PhotonNetwork.JoinRoom(roomName);
                GUILayout.EndHorizontal();
            }
            if (PhotonNetwork.InRoom)
            {
                GUILayout.Label("LOBBY: " + PhotonNetwork.CurrentRoom.Name);
                foreach (Player p in PhotonNetwork.PlayerList) GUILayout.Label("• " + p.NickName);
                if (PhotonNetwork.IsMasterClient && GUILayout.Button("START RACE")) StartRace();
                if (GUILayout.Button("Leave Room")) PhotonNetwork.LeaveRoom();
            }
            if (GUILayout.Button("Refresh Leaderboard")) account.RefreshLeaderboard();
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(160));
            GUILayout.Label(account.Leaderboard);
            GUILayout.EndScrollView();
        }
        GUILayout.Label(info);
    }

    void DrawRace()
    {
        GUILayout.Label("LEVEL " + level + "/6: " + CubethonLevels.Names[Mathf.Clamp(level-1,0,5)]);
        GUILayout.Label("A/D or arrows: steer | Space: jump");
        GUILayout.Label("Total points: " + cumulativeScore);
        if (localRunner != null)
        {
            GUILayout.Label("Score: " + localRunner.Score);
            GUILayout.Label(localRunner.Finished ? "YOU FINISHED!" : localRunner.Alive ? "RUN! Dodge the red blocks." : "CRASHED! Try again.");
        }
        GUILayout.Label(announcement);
        if (PhotonNetwork.IsMasterClient && PhotonNetwork.InRoom && EveryoneFinished())
        {
            if (level < CubethonLevels.Count && GUILayout.Button("NEXT LEVEL (" + (level+1) + "/6)"))
            {
                announcement = "";
                PhotonNetwork.LoadLevel(CubethonLevels.Scene(level+1));
            }
            else if (level == CubethonLevels.Count)
                GUILayout.Label("ALL SIX LEVELS COMPLETE! Return to the lobby.");
        }
        else if (PhotonNetwork.InRoom && reportedResult) GUILayout.Label("Waiting for the other players to finish...");
        if (GUILayout.Button(showLeaderboard ? "Hide Top 10" : "Show Top 10")) showLeaderboard = !showLeaderboard;
        if (GUILayout.Button("Return to Lobby"))
        {
            if (PhotonNetwork.InRoom) PhotonNetwork.LeaveRoom();
            spawned = false;
            localRunner = null;
            SceneManager.LoadScene("CubethonMenu");
        }
    }
}
