using System.Text;
using System.Text.RegularExpressions;
using Oracle.ManagedDataAccess.Client;

namespace HelperManager.Extractor;

/// <summary>
/// 쿼리 결과를 Query Store 화면이 읽는 쿼리 모음 XML(ALL_QUERIES_ORACLE.xml)로 써 내보냅니다.
///
/// EQS 툴과 같은 방식으로, DB 에서는 QUERYID / QUERYTEXT 만 그대로 받아오고
/// &lt;sql&gt; 블록 가공은 여기서 한다. (DB 에서 CLOB 에 정규식을 돌리면 행마다 임시 LOB 이
/// 만들어져 몇 배 느리다)
///
///   &lt;?xml version="1.0" encoding="utf-8"?&gt;
///   &lt;query&gt;
///     &lt;sql id="..."&gt;
///   (QUERYTEXT 에서 앞뒤 &lt;sql ...&gt; / &lt;/sql&gt; 태그를 뗀 본문)
///   &lt;/sql&gt;
///   &lt;/query&gt;
///
/// id 는 EQS 내보내기와 같게 QUERYTEXT 맨 앞 &lt;sql id="..."&gt; 의 값을 쓰고,
/// 태그가 없는 행만 QUERYID 를 쓴다.
/// EQS 에서 내려받던 기존 파일과 같게 BOM 없는 UTF-8, CRLF 줄바꿈으로 쓴다.
/// </summary>
public static partial class XmlResultWriter
{
    private const string NewLine = "\r\n";

    /// <summary>본문 맨 앞의 여는 태그(&lt;sql ...&gt; / &lt;SQL ...&gt;)와 그 안의 id 값.</summary>
    [GeneratedRegex("""^<sql[^>]*>""", RegexOptions.IgnoreCase)]
    private static partial Regex OpenTagPattern();

    [GeneratedRegex("""^<sql\s+id\s*=\s*"(?<id>[^"]*)"[^>]*>""", RegexOptions.IgnoreCase)]
    private static partial Regex OpenTagIdPattern();

    /// <summary>쿼리를 실행해 결과를 <paramref name="filePath"/> 에 쓰고, 기록한 블록 수를 돌려준다.</summary>
    public static long Write(OracleConnection connection, string sql, string filePath, int commandTimeoutSeconds)
    {
        // 다 쓰기 전에 죽어도 기존 파일이 반쪽짜리로 덮이지 않도록, 임시 파일에 쓰고 마지막에 바꾼다.
        var tempPath = filePath + ".tmp";

        using var command = new OracleCommand(sql, connection)
        {
            CommandTimeout = commandTimeoutSeconds,
            FetchSize = 1024 * 1024,
            // CLOB 을 행마다 따로 왕복해서 가져오지 않고 한 번에 받는다(-1 = 전체).
            InitialLOBFetchSize = -1,
        };

        long rows = 0;
        using (var writer = new StreamWriter(tempPath, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)))
        using (var reader = command.ExecuteReader())
        {
            writer.NewLine = NewLine;

            var idOrdinal = reader.GetOrdinal("QUERYID");
            var textOrdinal = reader.GetOrdinal("QUERYTEXT");

            writer.WriteLine("""<?xml version="1.0" encoding="utf-8"?>""");
            writer.WriteLine("<query>");

            while (reader.Read())
            {
                if (reader.IsDBNull(textOrdinal))
                {
                    continue;
                }

                var queryId = reader.IsDBNull(idOrdinal) ? string.Empty : reader.GetString(idOrdinal);
                var (id, body) = Unwrap(reader.GetString(textOrdinal), queryId);

                writer.Write("  <sql id=\"");
                writer.Write(id);
                writer.Write("\">");
                writer.Write(NewLine);
                writer.Write(body);
                writer.Write(NewLine);
                writer.WriteLine("</sql>");
                rows++;
            }

            writer.Write("</query>");
        }

        File.Move(tempPath, filePath, overwrite: true);
        return rows;
    }

    /// <summary>
    /// QUERYTEXT 앞뒤의 &lt;sql ...&gt; / &lt;/sql&gt; 태그(와 그 바깥 공백)를 떼어 본문만 남기고,
    /// 여는 태그에 id 가 있으면 그 값을, 없으면 <paramref name="queryId"/> 를 id 로 돌려준다.
    /// </summary>
    private static (string Id, string Body) Unwrap(string text, string queryId)
    {
        var id = queryId;
        var body = text.TrimStart();

        var open = OpenTagPattern().Match(body);
        if (open.Success)
        {
            var idMatch = OpenTagIdPattern().Match(open.Value);
            if (idMatch.Success && idMatch.Groups["id"].Length > 0)
            {
                id = idMatch.Groups["id"].Value;
            }

            body = body[open.Length..].TrimStart();
        }

        body = body.TrimEnd();
        if (body.EndsWith("</sql>", StringComparison.OrdinalIgnoreCase))
        {
            body = body[..^"</sql>".Length].TrimEnd();
        }

        return (id, body);
    }
}
