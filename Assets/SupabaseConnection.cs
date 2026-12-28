using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public sealed class SupabaseConnection : MonoBehaviour
{
    private const string HealthPath = "/auth/v1/health";
    private const string PublishableKeyPrefix = "sb_publishable_";

    [SerializeField, InspectorName("Project URL"), Tooltip("Supabase 프로젝트의 기본 HTTPS 주소")]
    private string projectUrl;
    [SerializeField, InspectorName("Publishable Key"), Tooltip("sb_publishable_로 시작하는 Supabase 공개 키")]
    private string publishableKey;
    [SerializeField, Min(1)] private int timeoutSeconds = 10;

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
        string userAccessToken = null)
    {
        var request = new UnityWebRequest(new Uri(projectUri, path), method, new DownloadHandlerBuffer(), null)
        {
            timeout = timeoutSeconds,
            redirectLimit = 0
        };
        request.SetRequestHeader("apikey", apiKey);

        // Authorization은 로그인 응답에서 받은 사용자 액세스 토큰에만 사용한다.
        if (!string.IsNullOrWhiteSpace(userAccessToken))
            request.SetRequestHeader("Authorization", $"Bearer {userAccessToken}");

        return request;
    }
}
