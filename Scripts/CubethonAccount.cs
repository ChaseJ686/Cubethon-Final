
using System;
using System.Collections;
using System.Text;
using UnityEngine;

#if CUBETHON_PLAYFAB
using PlayFab;
using PlayFab.ClientModels;
using PlayFab.AuthenticationModels;
using UnityEngine.Networking;
#endif

// PlayFab registration and login use the classic Client API.
// Scores and leaderboards use the Progression V2 API.
public class CubethonAccount : MonoBehaviour
{
    public static CubethonAccount Instance { get; private set; }

    public bool LoggedIn { get; private set; }
    public string DisplayName { get; private set; } = "";
    public string Status { get; private set; } =
        "Please register or sign in.";
    public string Leaderboard { get; private set; } =
        "Log in to see the leaderboard.";

    CubethonConfig config;

#if CUBETHON_PLAYFAB
    string entityToken;
    bool scoreRequestInProgress;
    bool leaderboardRequestInProgress;

    [Serializable]
    class ScoreValue
    {
        public string Name;
        public string[] Scores;
    }

    [Serializable]
    class ScoreSubmission
    {
        public ScoreValue[] Statistics;
    }

    [Serializable]
    class TopTenRequest
    {
        public string LeaderboardName;
        public int PageSize;
        public int StartingPosition;
    }

    [Serializable]
    class EntryEntity
    {
        public string Id;
        public string Type;
    }

    [Serializable]
    class RankingEntry
    {
        public string DisplayName;
        public int Rank;
        public string[] Scores;
        public EntryEntity Entity;
    }

    [Serializable]
    class LeaderboardData
    {
        public RankingEntry[] Rankings;
    }

    [Serializable]
    class LeaderboardResponse
    {
        public LeaderboardData data;
    }

    [Serializable]
    class ApiErrorResponse
    {
        public string error;
        public string errorMessage;
        public int errorCode;
    }
#endif

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        config = Resources.Load<CubethonConfig>("CubethonConfig");

#if CUBETHON_PLAYFAB
        if (config != null)
        {
            PlayFabSettings.staticSettings.TitleId =
                config.playFabTitleId;
        }
#else
        Status = "Install classic PlayFab UnitySDK and enable CUBETHON_PLAYFAB.";
#endif
    }

    public void Register(
        string username,
        string email,
        string password)
    {
#if CUBETHON_PLAYFAB
        if (!Ready()) return;

        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(password) ||
            password.Length < 6)
        {
            Status = "Enter a name, email, and password of at least 6 characters.";
            return;
        }

        Status = "Creating account...";

        PlayFabClientAPI.RegisterPlayFabUser(
            new RegisterPlayFabUserRequest
            {
                Username = username.Trim(),
                Email = email.Trim(),
                Password = password,
                DisplayName = username.Trim(),
                RequireBothUsernameAndEmail = true
            },
            result =>
            {
                string token = result.EntityToken != null
                    ? result.EntityToken.EntityToken
                    : null;

                CompleteLogin(username.Trim(), token);
            },
            OnError
        );
#else
        NotInstalled();
#endif
    }

    public void Login(
        string emailOrUsername,
        string password)
    {
#if CUBETHON_PLAYFAB
        if (!Ready()) return;

        if (string.IsNullOrWhiteSpace(emailOrUsername) ||
            string.IsNullOrEmpty(password))
        {
            Status = "Enter your username or email and password.";
            return;
        }

        Status = "Signing in...";

        if (emailOrUsername.Contains("@"))
        {
            PlayFabClientAPI.LoginWithEmailAddress(
                new LoginWithEmailAddressRequest
                {
                    Email = emailOrUsername.Trim(),
                    Password = password
                },
                result =>
                {
                    string name =
                        result.InfoResultPayload != null &&
                        result.InfoResultPayload.PlayerProfile != null
                        ? result.InfoResultPayload.PlayerProfile.DisplayName
                        : emailOrUsername.Split('@')[0];

                    string token = result.EntityToken != null
                        ? result.EntityToken.EntityToken
                        : null;

                    CompleteLogin(name, token);
                },
                OnError
            );
        }
        else
        {
            PlayFabClientAPI.LoginWithPlayFab(
                new LoginWithPlayFabRequest
                {
                    Username = emailOrUsername.Trim(),
                    Password = password
                },
                result =>
                {
                    string name =
                        result.InfoResultPayload != null &&
                        result.InfoResultPayload.PlayerProfile != null
                        ? result.InfoResultPayload.PlayerProfile.DisplayName
                        : emailOrUsername.Trim();

                    string token = result.EntityToken != null
                        ? result.EntityToken.EntityToken
                        : null;

                    CompleteLogin(name, token);
                },
                OnError
            );
        }
#else
        NotInstalled();
#endif
    }

    public void SubmitScore(int score)
    {
#if CUBETHON_PLAYFAB
        if (!LoggedIn || scoreRequestInProgress)
            return;

        if (string.IsNullOrEmpty(entityToken))
        {
            Status = "Log in again to submit scores.";
            return;
        }

        scoreRequestInProgress = true;

        string statistic = ScoreStatisticName();

        var request = new ScoreSubmission
        {
            Statistics = new[]
            {
                new ScoreValue
                {
                    Name = statistic,
                    Scores = new[]
                    {
                        Math.Max(0, score).ToString(
                            System.Globalization.CultureInfo.InvariantCulture)
                    }
                }
            }
        };

        Status = "Saving score...";

        StartCoroutine(
            PostV2(
                "Statistic/UpdateStatistics",
                JsonUtility.ToJson(request),
                response =>
                {
                    scoreRequestInProgress = false;
                    Status = "Score submitted: " + score;
                    RefreshLeaderboard();
                },
                message =>
                {
                    scoreRequestInProgress = false;
                    Status = "Score upload failed: " + message;
                    Debug.LogWarning(Status);
                }
            )
        );
#else
        NotInstalled();
#endif
    }

    public void RefreshLeaderboard()
    {
#if CUBETHON_PLAYFAB
        if (!LoggedIn || leaderboardRequestInProgress)
            return;

        if (string.IsNullOrEmpty(entityToken))
        {
            Leaderboard =
                "Log in again to view the leaderboard.";
            return;
        }

        leaderboardRequestInProgress = true;

        var request = new TopTenRequest
        {
            LeaderboardName = ScoreStatisticName(),
            PageSize = 10,
            StartingPosition = 1
        };

        Leaderboard = "Loading global top 10...";

        StartCoroutine(
            PostV2(
                "Leaderboard/GetLeaderboard",
                JsonUtility.ToJson(request),
                response =>
                {
                    leaderboardRequestInProgress = false;

                    LeaderboardResponse parsed;

                    try
                    {
                        parsed =
                            JsonUtility.FromJson<LeaderboardResponse>(
                                response);
                    }
                    catch (Exception e)
                    {
                        Leaderboard =
                            "Could not read leaderboard response.";
                        Debug.LogWarning(e.Message);
                        return;
                    }

                    var sb =
                        new StringBuilder("GLOBAL TOP 10\n\n");

                    RankingEntry[] rows =
                        parsed != null && parsed.data != null
                        ? parsed.data.Rankings
                        : null;

                    if (rows == null || rows.Length == 0)
                    {
                        sb.Append(
                            "No scores yet. Finish a race!");
                    }
                    else
                    {
                        foreach (RankingEntry row in rows)
                        {
                            string playerName =
                                !string.IsNullOrEmpty(row.DisplayName)
                                ? row.DisplayName
                                : row.Entity != null
                                ? row.Entity.Id
                                : "Player";

                            string value =
                                row.Scores != null &&
                                row.Scores.Length > 0
                                ? row.Scores[0]
                                : "0";

                            sb.Append(row.Rank)
                              .Append(". ")
                              .Append(playerName)
                              .Append("  ")
                              .Append(value)
                              .Append('\n');
                        }
                    }

                    Leaderboard = sb.ToString();
                },
                message =>
                {
                    leaderboardRequestInProgress = false;
                    Leaderboard =
                        "Leaderboard unavailable: " + message;
                    Debug.LogWarning(Leaderboard);
                }
            )
        );
#else
        NotInstalled();
#endif
    }

#if CUBETHON_PLAYFAB

    string ScoreStatisticName()
    {
        return config != null &&
               !string.IsNullOrWhiteSpace(
                   config.scoreStatisticName)
            ? config.scoreStatisticName
            : "CubethonBestScore";
    }

    bool Ready()
    {
        if (config == null ||
            string.IsNullOrWhiteSpace(
                config.playFabTitleId))
        {
            Status =
                "Set PlayFab Title ID in Assets/CubethonFinal/Resources/CubethonConfig.";
            return false;
        }

        return true;
    }

    void CompleteLogin(string name, string token)
    {
        if (!string.IsNullOrEmpty(token))
        {
            OnLogin(name, token);
            return;
        }

        Status = "Connecting PlayFab V2...";

        PlayFabAuthenticationAPI.GetEntityToken(
            new GetEntityTokenRequest(),
            result =>
            {
                OnLogin(name, result.EntityToken);
            },
            OnError
        );
    }

    void OnLogin(string name, string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            Status =
                "PlayFab did not return an entity token. Sign in again.";
            return;
        }

        entityToken = token;
        LoggedIn = true;

        DisplayName =
            string.IsNullOrWhiteSpace(name)
            ? "Runner"
            : name;

        Status = "Signed in as " + DisplayName;

        RefreshLeaderboard();
    }

    IEnumerator PostV2(
        string endpoint,
        string json,
        Action<string> success,
        Action<string> failure)
    {
        string url =
            "https://" +
            config.playFabTitleId +
            ".playfabapi.com/" +
            endpoint;

        using (UnityWebRequest request =
            new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler =
                new UploadHandlerRaw(
                    Encoding.UTF8.GetBytes(json));

            request.downloadHandler =
                new DownloadHandlerBuffer();

            request.SetRequestHeader(
                "Content-Type",
                "application/json");

            request.SetRequestHeader(
                "X-EntityToken",
                entityToken);

            request.timeout = 20;

            yield return request.SendWebRequest();

            if (request.result !=
                    UnityWebRequest.Result.Success ||
                request.responseCode < 200 ||
                request.responseCode >= 300)
            {
                string detail =
                    string.IsNullOrEmpty(request.error)
                    ? "HTTP " + request.responseCode
                    : request.error;

                try
                {
                    var error =
                        JsonUtility.FromJson<ApiErrorResponse>(
                            request.downloadHandler.text);

                    if (error != null &&
                        !string.IsNullOrEmpty(
                            error.errorMessage))
                    {
                        detail =
                            error.errorMessage +
                            " (" +
                            error.errorCode +
                            ")";
                    }
                }
                catch (Exception)
                {
                }

                failure(detail);
            }
            else
            {
                success(request.downloadHandler.text);
            }
        }
    }

    void OnError(PlayFabError error)
    {
        Status = error.GenerateErrorReport();
        Debug.LogWarning(Status);
    }

#endif

    void NotInstalled()
    {
        Status =
            "Install classic PlayFab UnitySDK and enable CUBETHON_PLAYFAB.";
    }
}
