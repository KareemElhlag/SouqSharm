namespace SouqSharm.Api.Shared.Platform;

/// <summary>
/// Development only: GET /swagger shows Swagger UI over /openapi/v1.json (no NuGet package: the UI comes from unpkg).
/// A token box on the page adds "Authorization: Bearer …" to every request (paste the access token from login).
/// </summary>
internal static class SwaggerUiPage
{
    public const string Path = "/swagger";

    /// <summary>Only this page may load the Swagger UI scripts and styles (the API keeps default-src 'none').</summary>
    public const string ContentSecurityPolicy =
        "default-src 'none'; script-src 'unsafe-inline' https://unpkg.com; style-src 'unsafe-inline' https://unpkg.com; " +
        "img-src data: https://unpkg.com; connect-src 'self'; frame-ancestors 'none'";

    public const string Html = """
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>SouqSharm API (Development)</title>
          <link rel="stylesheet" href="https://unpkg.com/swagger-ui-dist@5/swagger-ui.css" />
          <style>
            body { margin: 0; font-family: sans-serif; }
            #token { display: flex; gap: 8px; align-items: center; padding: 8px 16px; background: #1b1b1b; color: #fff; }
            #token input { flex: 1; padding: 6px; font-family: monospace; }
          </style>
        </head>
        <body>
          <div id="token">
            <label for="bearer">Bearer token</label>
            <input id="bearer" placeholder="paste the accessToken from POST /api/identity/auth/login" />
          </div>
          <div id="swagger-ui"></div>
          <script src="https://unpkg.com/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
          <script>
            const box = document.getElementById('bearer');
            box.value = sessionStorage.getItem('souq-token') || '';
            box.addEventListener('change', () => sessionStorage.setItem('souq-token', box.value.trim()));
            window.ui = SwaggerUIBundle({
              url: '/openapi/v1.json',
              dom_id: '#swagger-ui',
              deepLinking: true,
              requestInterceptor: (request) => {
                const token = box.value.trim();
                if (token) { request.headers['Authorization'] = 'Bearer ' + token; }
                return request;
              }
            });
          </script>
        </body>
        </html>
        """;
}
