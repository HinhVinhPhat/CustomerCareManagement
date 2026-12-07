using System.Text;
using CcmWeb.Models.ViewModels;

namespace CcmWeb.Helpers;

/// <summary>
/// Đọc tệp CSV khách hàng (M17). Hàm thuần, không đọc cơ sở dữ liệu, nên kiểm thử được bằng chuỗi
/// dựng sẵn. Quy tắc theo RFC 4180 vừa đủ dùng: ô có dấu phẩy, nháy kép hoặc xuống dòng phải bọc
/// trong nháy kép; một nháy kép bên trong viết thành hai nháy kép.
/// </summary>
public static class CustomerCsv
{
    /// <summary>Tên cột bắt buộc; các cột còn lại thiếu thì coi như trống.</summary>
    private const string NameHeader = "CustomerName";

    private static readonly string[] Headers =
    [
        NameHeader, "CustomerType", "Email", "Phone", "Gender",
        "DateOfBirth", "Address", "Source", "OwnerUsername"
    ];

    /// <summary>
    /// Đọc nội dung CSV thành các dòng dữ liệu. Dòng tiêu đề bị bỏ qua; số dòng là dòng vật lý của
    /// tệp (tính cả tiêu đề) để thông báo lỗi khớp với thứ người dùng thấy trong Excel.
    /// </summary>
    public static IReadOnlyList<CustomerImportRow> Read(string text)
    {
        var records = Split(text);

        if (records.Count == 0)
        {
            throw new BusinessException("Validation_ImportHeader");
        }

        var header = records[0].Fields
            .Select((name, index) => (Name: name.Trim().TrimStart('\uFEFF'), Index: index))
            .GroupBy(pair => pair.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Index, StringComparer.OrdinalIgnoreCase);

        if (!header.ContainsKey(NameHeader))
        {
            throw new BusinessException("Validation_ImportHeader");
        }

        var rows = new List<CustomerImportRow>();

        foreach (var record in records.Skip(1))
        {
            // A completely empty line is not a data row; Excel often leaves one at the end.
            if (record.Fields.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            string Value(string name) =>
                header.TryGetValue(name, out var index) && index < record.Fields.Count
                    ? record.Fields[index].Trim()
                    : string.Empty;

            rows.Add(new CustomerImportRow(
                LineNumber: record.LineNumber,
                CustomerName: Value(NameHeader),
                CustomerType: NullIfEmpty(Value("CustomerType")),
                Email: NullIfEmpty(Value("Email")),
                Phone: NullIfEmpty(Value("Phone")),
                Gender: NullIfEmpty(Value("Gender")),
                DateOfBirth: NullIfEmpty(Value("DateOfBirth")),
                Address: NullIfEmpty(Value("Address")),
                Source: NullIfEmpty(Value("Source")),
                OwnerUsername: NullIfEmpty(Value("OwnerUsername"))));
        }

        return rows;
    }

    /// <summary>Nội dung tệp mẫu, UTF-8 có BOM khi tải về, đọc lại được bằng chính <see cref="Read"/>.</summary>
    public static string Template()
    {
        var rows = new List<IReadOnlyList<string?>>
        {
            Headers,
            new string?[]
            {
                "Công ty TNHH Minh Long", "Business", "minhlong@example.com", "0281111222",
                null, null, "12 Nguyễn Huệ, Phường Sài Gòn, TP. Hồ Chí Minh", "Giới thiệu", "mary"
            },
            new string?[]
            {
                "Trần Thị Lan", "Individual", "lan.tran@example.com", "0901234567",
                "Female", "20/05/1992", "45 Lê Lợi, Phường Bến Nghé, TP. Hồ Chí Minh", "Website", ""
            }
        };

        return CsvWriter.Build(rows);
    }

    /// <summary>Tách cả tệp thành các bản ghi; mỗi bản ghi nhớ dòng bắt đầu để báo lỗi.</summary>
    private static List<Record> Split(string text)
    {
        var records = new List<Record>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var line = 1;
        var recordLine = 1;
        var inQuotes = false;
        var index = 0;

        void EndField()
        {
            fields.Add(field.ToString());
            field.Clear();
        }

        void EndRecord()
        {
            EndField();

            if (fields.Any(value => value.Length > 0) || fields.Count > 1)
            {
                records.Add(new Record(recordLine, fields));
            }

            fields = [];
            recordLine = line;
        }

        while (index < text.Length)
        {
            var character = text[index];

            if (inQuotes)
            {
                if (character == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        field.Append('"');
                        index += 2;
                        continue;
                    }

                    inQuotes = false;
                    index++;
                    continue;
                }

                if (character == '\n')
                {
                    line++;
                }

                field.Append(character);
                index++;
                continue;
            }

            switch (character)
            {
                case '"':
                    inQuotes = true;
                    index++;
                    break;
                case ',':
                    EndField();
                    index++;
                    break;
                case '\r':
                    EndRecord();
                    index += index + 1 < text.Length && text[index + 1] == '\n' ? 2 : 1;
                    line++;
                    recordLine = line;
                    break;
                case '\n':
                    EndRecord();
                    index++;
                    line++;
                    recordLine = line;
                    break;
                default:
                    field.Append(character);
                    index++;
                    break;
            }
        }

        // The last record has no line break after it.
        if (field.Length > 0 || fields.Count > 0)
        {
            EndRecord();
        }

        return records;
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private sealed record Record(int LineNumber, List<string> Fields);
}
