using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public sealed class SupabaseConnection : MonoBehaviour
{
    private const string HealthPath = "/auth/v1/health";
    private const string PublishableKeyPrefix = "sb_publishable_";
    private const string SignUpPath = "/auth/v1/signup";
    private const string SignInPath = "/auth/v1/token?grant_type=password";
    private const string ScoresPath = "/rest/v1/scores";
    private const string SavesPath = "/rest/v1/saves";
    private const string SaveColumns = "nickname,best_score,play_count,total_lines";
    private const int SaveAttempts = 4;
    internal const int RankingLimit = 10;

    [SerializeField, InspectorName("Project URL"), Tooltip("Supabase 프로젝트의 기본 HTTPS 주소")]
    private string projectUrl;
    [SerializeField, InspectorName("Publishable Key"), Tooltip("sb_publishable_로 시작하는 Supabase 공개 키")]
    private string publishableKey;
    [SerializeField, Min(1)] private int timeoutSeconds = 10;

    private string userAccessToken;
    private Guid? signedInUserId;

    [Serializable]
    private sealed class Credentials
    {
        public string email;
        public string password;
    }

    [Serializable]
    private sealed class SignUpCredentials
    {
        public string email;
        public string password;
        public UserMetadata data;
    }

    [Serializable]
    private sealed class UserMetadata
    {
        public string nickname;
    }

    [Serializable]
    private sealed class AuthUser
    {
        public string id;
        public UserMetadata user_metadata;
    }

    [Serializable]
    private sealed class AuthResponse
    {
        public string id;
        public string access_token;
        public AuthUser user;
        public string error_code;
    }

    [Serializable]
    private sealed class ScoreRecord
    {
        public string nickname;
        public int score;
    }

    [Serializable]
    internal sealed class RankingEntry
    {
        public string user_id;
        public string nickname;
        public int score;
        internal bool IsOwn { get; set; }
    }

    [Serializable]
    private sealed class RankingPage
    {
        public RankingEntry[] entries;
    }

    [Serializable]
    internal sealed class CloudSave
    {
        public string nickname;
        public int best_score;
        public int play_count;
        public int total_lines;
    }

    [Serializable]
    private sealed class SavePage
    {
        public CloudSave[] entries;
    }

    private IEnumerator Start()
    {
        if (!TryGetConfiguration(out Uri projectUri, out string apiKey, out string problem))
        {
            Debug.LogWarning($"[Supabase] 연결 확인 실패: {problem}", this);
            yield break;
        }

        using UnityWebRequest request = CreateRequest(projectUri, HealthPath, UnityWebRequest.kHttpVerbGET, apiKey);
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success && request.responseCode >= 200 && request.responseCode < 300)
        {
            Debug.Log($"[Supabase] 연결 확인 성공 (HTTP {request.responseCode})", this);
            yield break;
        }

        string reason = request.responseCode > 0 ? $"HTTP {request.responseCode}" : request.error;
        Debug.LogWarning($"[Supabase] 연결 확인 실패 ({reason})", this);
    }

    internal IEnumerator SignUp(string email, string password, string nickname, Action<string> completed)
    {
        var credentials = new SignUpCredentials
        {
            email = email,
            password = password,
            data = new UserMetadata { nickname = nickname }
        };

        yield return SendAuthRequest(SignUpPath, JsonUtility.ToJson(credentials), (response, problem) =>
        {
            if (problem == null && string.IsNullOrWhiteSpace(response?.id) && string.IsNullOrWhiteSpace(response?.user?.id))
                problem = "회원가입 응답을 확인할 수 없습니다. 다시 시도해 주세요.";

            completed(problem);
        });
    }

    internal IEnumerator SignIn(string email, string password, Action<string, string> completed)
    {
        var credentials = new Credentials { email = email, password = password };
        yield return SendAuthRequest(SignInPath, JsonUtility.ToJson(credentials), (response, problem) =>
        {
            if (problem != null)
            {
                completed(null, problem);
                return;
            }

            if (string.IsNullOrWhiteSpace(response?.access_token) || string.IsNullOrWhiteSpace(response.user?.id))
            {
                completed(null, "로그인 응답을 확인할 수 없습니다. 다시 시도해 주세요.");
                return;
            }

            userAccessToken = response.access_token;
            signedInUserId = Guid.TryParse(response.user.id, out Guid userId) ? userId : (Guid?)null;
            string nickname = response.user.user_metadata?.nickname;
            completed(string.IsNullOrWhiteSpace(nickname) ? "플레이어" : nickname.Trim(), null);
        });
    }

    internal IEnumerator LoadRanking(Action<IReadOnlyList<RankingEntry>, string> completed)
    {
        if (!TryGetConfiguration(out Uri projectUri, out string apiKey, out string problem))
        {
            completed(null, problem);
            yield break;
        }

        var ranking = new List<RankingEntry>(RankingLimit);
        var rankedUsers = new HashSet<Guid>();
        string rankingQuery = $"{ScoresPath}?select=user_id,nickname,score&order=score.desc,id.asc&limit={RankingLimit}";
        while (ranking.Count < RankingLimit)
        {
            // 이미 순위에 든 계정을 제외해 같은 계정의 기록을 여러 번 읽지 않는다.
            string path = rankedUsers.Count == 0
                ? rankingQuery
                : $"{rankingQuery}&user_id=not.in.({string.Join(",", rankedUsers)})";

            using UnityWebRequest request = CreateRequest(projectUri, path, UnityWebRequest.kHttpVerbGET, apiKey);
            request.SetRequestHeader("Accept-Profile", "public");
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success || request.responseCode < 200 || request.responseCode >= 300)
            {
                completed(null, request.responseCode switch
                {
                    0 => "서버에 연결하지 못했습니다.",
                    401 or 403 => "점수 표를 읽을 권한이 없습니다.",
                    404 => "서버에서 점수 표를 찾을 수 없습니다.",
                    429 => "요청이 너무 많습니다. 잠시 뒤 다시 시도해 주세요.",
                    _ => $"서버에서 오류가 발생했습니다. (HTTP {request.responseCode})"
                });
                yield break;
            }

            RankingPage page = ReadRowList<RankingPage>(request.downloadHandler.text);
            if (page?.entries == null)
            {
                completed(null, "서버의 랭킹 응답을 읽을 수 없습니다.");
                yield break;
            }

            if (page.entries.Length == 0)
                break;

            int previousCount = ranking.Count;
            foreach (RankingEntry entry in page.entries)
            {
                if (entry == null || !Guid.TryParse(entry.user_id, out Guid userId) || !rankedUsers.Add(userId))
                    continue;

                entry.IsOwn = signedInUserId == userId;
                ranking.Add(entry);
                if (ranking.Count == RankingLimit)
                    break;
            }

            if (previousCount == ranking.Count)
            {
                completed(null, "서버의 랭킹 기록을 확인할 수 없습니다.");
                yield break;
            }
        }

        completed(ranking, null);
    }

    internal IEnumerator LoadSave(Action<CloudSave, string> completed)
    {
        if (!TryGetSaveConfiguration(out Uri projectUri, out string apiKey, out Guid userId, out string problem))
        {
            completed(null, problem);
            yield break;
        }

        yield return ReadSave(projectUri, apiKey, userId, completed);
    }

    internal IEnumerator UpdateSave(string nickname, int roundScore, int clearedLines, Action<CloudSave, string> completed)
    {
        if (!TryGetSaveConfiguration(out Uri projectUri, out string apiKey, out Guid userId, out string problem))
        {
            completed(null, problem);
            yield break;
        }

        for (int attempt = 0; attempt < SaveAttempts; attempt++)
        {
            CloudSave current = null;
            yield return ReadSave(projectUri, apiKey, userId, (save, error) =>
            {
                current = save;
                problem = error;
            });

            if (problem != null)
            {
                completed(null, problem);
                yield break;
            }

            int previousPlays = current?.play_count ?? 0;
            long totalLines = (long)(current?.total_lines ?? 0) + clearedLines;
            if (previousPlays == int.MaxValue || totalLines > int.MaxValue)
            {
                completed(null, "누적 기록이 저장할 수 있는 범위를 넘었습니다.");
                yield break;
            }

            var updated = new CloudSave
            {
                nickname = nickname,
                best_score = Math.Max(current?.best_score ?? 0, roundScore),
                play_count = previousPlays + 1,
                total_lines = (int)totalLines
            };

            bool inserting = current == null;
            // 판 수가 그대로일 때만 수정해 다른 기기에서 저장한 기록을 덮어쓰지 않는다.
            string path = inserting
                ? SavesPath
                : $"{SavesPath}?user_id=eq.{userId:D}&play_count=eq.{previousPlays}&select={SaveColumns}";
            using UnityWebRequest request = CreateRequest(projectUri, path, inserting ? UnityWebRequest.kHttpVerbPOST : "PATCH",
                apiKey, JsonUtility.ToJson(updated), useSession: true);
            request.SetRequestHeader("Content-Profile", "public");
            request.SetRequestHeader("Prefer", inserting ? "return=minimal, missing=default" : "return=representation");
            yield return request.SendWebRequest();

            if (inserting && request.responseCode == 409)
                continue;

            if (!SaveRequestSucceeded(request))
            {
                completed(null, GetSaveFailure(request.responseCode));
                yield break;
            }

            if (inserting)
            {
                completed(updated, null);
                yield break;
            }

            SavePage page = ReadRowList<SavePage>(request.downloadHandler.text);
            if (page?.entries?.Length == 0)
                continue;

            if (page?.entries?.Length != 1 || page.entries[0] == null)
            {
                completed(null, "서버의 저장 응답을 확인할 수 없습니다.");
                yield break;
            }

            completed(page.entries[0], null);
            yield break;
        }

        completed(null, "다른 기기에서 기록이 계속 변경되어 저장하지 못했습니다.");
    }

    private IEnumerator ReadSave(Uri projectUri, string apiKey, Guid userId, Action<CloudSave, string> completed)
    {
        string path = $"{SavesPath}?user_id=eq.{userId:D}&select={SaveColumns}";
        using UnityWebRequest request = CreateRequest(projectUri, path, UnityWebRequest.kHttpVerbGET, apiKey, useSession: true);
        request.SetRequestHeader("Accept-Profile", "public");
        yield return request.SendWebRequest();

        if (!SaveRequestSucceeded(request))
        {
            completed(null, GetSaveFailure(request.responseCode));
            yield break;
        }

        SavePage page = ReadRowList<SavePage>(request.downloadHandler.text);
        if (page?.entries?.Length == 0)
            completed(null, null);
        else if (page?.entries?.Length == 1 && page.entries[0] != null)
            completed(page.entries[0], null);
        else
            completed(null, "서버의 내 기록을 읽을 수 없습니다.");
    }

    private bool TryGetSaveConfiguration(out Uri projectUri, out string apiKey, out Guid userId, out string problem)
    {
        userId = signedInUserId.GetValueOrDefault();
        if (signedInUserId.HasValue && !string.IsNullOrWhiteSpace(userAccessToken))
            return TryGetConfiguration(out projectUri, out apiKey, out problem);

        projectUri = null;
        apiKey = null;
        problem = "내 기록을 사용하려면 로그인해야 합니다.";
        return false;
    }

    private static bool SaveRequestSucceeded(UnityWebRequest request) =>
        request.result == UnityWebRequest.Result.Success && request.responseCode >= 200 && request.responseCode < 300;

    private static string GetSaveFailure(long status) => status switch
    {
        0 => "서버 응답을 확인하지 못했습니다.",
        401 => "로그인이 만료됐습니다. 다시 로그인해 주세요.",
        403 => "내 기록에 접근할 권한이 없습니다.",
        404 => "서버의 내 기록 표를 찾을 수 없습니다.",
        _ => $"서버에서 요청을 처리하지 못했습니다. (HTTP {status})"
    };

    internal IEnumerator UploadScore(string nickname, int score, Action<string> completed)
    {
        if (score <= 0)
        {
            completed("저장할 점수가 없습니다.");
            yield break;
        }

        if (string.IsNullOrWhiteSpace(userAccessToken))
        {
            completed("기록을 저장하려면 로그인해야 합니다.");
            yield break;
        }

        if (!TryGetConfiguration(out Uri projectUri, out string apiKey, out string problem))
        {
            completed(problem);
            yield break;
        }

        var record = new ScoreRecord { nickname = nickname, score = score };
        using UnityWebRequest request = CreateRequest(projectUri, ScoresPath, UnityWebRequest.kHttpVerbPOST, apiKey,
            JsonUtility.ToJson(record), useSession: true);
        // id, user_id, created_at은 표에 설정된 기본값으로 채운다.
        request.SetRequestHeader("Content-Profile", "public");
        request.SetRequestHeader("Prefer", "return=minimal, missing=default");
        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success && request.responseCode >= 200 && request.responseCode < 300)
        {
            completed(null);
            yield break;
        }

        completed(request.responseCode switch
        {
            0 => "서버 응답을 확인하지 못했습니다. 인터넷 연결을 확인해 주세요.",
            401 => "로그인이 만료되었거나 인증에 실패했습니다. 다시 로그인해 주세요.",
            403 => "점수 표에 기록을 추가할 권한이 없습니다.",
            404 => "서버에서 점수 표(scores)를 찾을 수 없습니다.",
            429 => "요청이 너무 많아 지금 저장할 수 없습니다.",
            >= 500 => "점수 서버에서 오류가 발생했습니다.",
            _ => $"서버가 기록을 받아들이지 않았습니다. (HTTP {request.responseCode})"
        });
    }

    private IEnumerator SendAuthRequest(string path, string json, Action<AuthResponse, string> completed)
    {
        if (!TryGetConfiguration(out Uri projectUri, out string apiKey, out string problem))
        {
            completed(null, problem);
            yield break;
        }

        using UnityWebRequest request = CreateRequest(projectUri, path, UnityWebRequest.kHttpVerbPOST, apiKey, json);
        yield return request.SendWebRequest();

        AuthResponse response = ReadJson<AuthResponse>(request.downloadHandler.text);
        if (request.result != UnityWebRequest.Result.Success || request.responseCode < 200 || request.responseCode >= 300)
            problem = GetAuthFailure(response?.error_code, request.responseCode);

        completed(response, problem);
    }

    private static T ReadJson<T>(string json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonUtility.FromJson<T>(json);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static T ReadRowList<T>(string json) where T : class
    {
        string rows = json?.Trim();
        return rows != null && rows.StartsWith("[", StringComparison.Ordinal)
            ? ReadJson<T>("{\"entries\":" + rows + "}")
            : null;
    }

    private static string GetAuthFailure(string errorCode, long status)
    {
        switch (errorCode)
        {
            case "invalid_credentials":
            case "user_not_found":
                return "이메일 또는 비밀번호가 올바르지 않습니다.";
            case "email_not_confirmed":
                return "아직 이메일을 인증하지 않았습니다. 받은 메일의 인증 링크를 확인해 주세요.";
            case "email_exists":
            case "user_already_exists":
                return "이미 가입한 이메일입니다. 로그인해 주세요.";
            case "email_address_invalid":
            case "invalid_email":
                return "올바른 이메일 주소를 입력해 주세요.";
            case "weak_password":
                return "비밀번호가 서버의 보안 조건을 충족하지 않습니다.";
            case "signup_disabled":
            case "email_provider_disabled":
                return "서버에서 이메일 회원가입을 사용할 수 없습니다.";
            case "email_address_not_authorized":
                return "서버에서 이 주소로 인증 메일을 보낼 수 없습니다.";
            case "captcha_failed":
                return "서버에서 추가 보안 확인을 요구해 요청을 완료할 수 없습니다.";
            case "over_request_rate_limit":
            case "over_email_send_rate_limit":
                return "요청이 너무 많습니다. 잠시 뒤 다시 시도해 주세요.";
            case "user_banned":
                return "이 계정은 현재 로그인할 수 없습니다.";
        }

        return status switch
        {
            0 => "서버에 연결하지 못했습니다. 인터넷 연결을 확인하고 다시 시도해 주세요.",
            401 or 403 => "서버가 요청을 거부했습니다. 서버 설정과 공개 키를 확인해 주세요.",
            429 => "요청이 너무 많습니다. 잠시 뒤 다시 시도해 주세요.",
            >= 500 => "서버에서 오류가 발생했습니다. 잠시 뒤 다시 시도해 주세요.",
            _ => $"서버가 요청을 처리하지 못했습니다. 입력 내용을 확인해 주세요. (HTTP {status})"
        };
    }

    private bool TryGetConfiguration(out Uri projectUri, out string apiKey, out string problem)
    {
        apiKey = publishableKey?.Trim();
        if (!Uri.TryCreate(projectUrl?.Trim(), UriKind.Absolute, out projectUri) ||
            projectUri.Scheme != Uri.UriSchemeHttps || projectUri.Host.Length == 0 ||
            projectUri.AbsolutePath != "/" || projectUri.Query.Length != 0 ||
            projectUri.Fragment.Length != 0 || projectUri.UserInfo.Length != 0)
        {
            problem = "Inspector의 Project URL에 Supabase 프로젝트 기본 HTTPS 주소를 입력하세요.";
            return false;
        }

        if (string.IsNullOrEmpty(apiKey) || !apiKey.StartsWith(PublishableKeyPrefix, StringComparison.Ordinal) ||
            apiKey.Length == PublishableKeyPrefix.Length || Array.Exists(apiKey.ToCharArray(), char.IsWhiteSpace))
        {
            problem = "Inspector의 Publishable Key에 sb_publishable_로 시작하는 공개 키를 입력하세요.";
            return false;
        }

        problem = null;
        return true;
    }

    private UnityWebRequest CreateRequest(Uri projectUri, string path, string method, string apiKey,
        string json = null, bool useSession = false)
    {
        UploadHandler upload = json == null ? null : new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        var request = new UnityWebRequest(new Uri(projectUri, path), method, new DownloadHandlerBuffer(), upload)
        {
            timeout = timeoutSeconds,
            redirectLimit = 0
        };
        request.SetRequestHeader("apikey", apiKey);
        if (upload != null)
            request.SetRequestHeader("Content-Type", "application/json");

        // Authorization은 로그인 응답에서 받은 사용자 액세스 토큰에만 사용한다.
        if (useSession && !string.IsNullOrWhiteSpace(userAccessToken))
            request.SetRequestHeader("Authorization", $"Bearer {userAccessToken}");

        return request;
    }
}
