using CcmWeb.Helpers;

namespace CcmWeb.Tests;

/// <summary>
/// Bộ đọc CSV của M17. Hàm thuần: mỗi quy tắc của RFC 4180 và mỗi lỗi ở mức tệp đều kiểm được bằng
/// một chuỗi dựng sẵn.
/// </summary>
public class CustomerCsvTests
{
    [Fact]
    public void A_quoted_field_may_carry_a_comma_and_a_quote()
    {
        var text = "CustomerName,Email,Address\n"
                 + "\"Công ty A, B\",a@example.com,\"12 Lê Lợi, \"\"Quận 1\"\"\"";

        var row = Assert.Single(CustomerCsv.Read(text));

        Assert.Equal("Công ty A, B", row.CustomerName);
        Assert.Equal("a@example.com", row.Email);
        Assert.Equal("12 Lê Lợi, \"Quận 1\"", row.Address);
        Assert.Equal(2, row.LineNumber);
    }

    [Fact]
    public void Quoted_newlines_stay_inside_one_row_and_line_numbers_follow_the_file()
    {
        var text = "CustomerName,Email\r\n"
                 + "\"Dòng một\nDòng hai\",one@example.com\r\n"
                 + "Khách hai,two@example.com\r\n";

        var rows = CustomerCsv.Read(text);

        Assert.Equal(2, rows.Count);
        Assert.Equal("Dòng một\nDòng hai", rows[0].CustomerName);
        // The header is line 1, so the first data row starts on line 2 and the quoted newline moves
        // the counter to line 3; the next record therefore starts on line 4.
        Assert.Equal(2, rows[0].LineNumber);
        Assert.Equal(4, rows[1].LineNumber);
    }

    [Fact]
    public void A_byte_order_mark_in_front_of_the_header_is_ignored()
    {
        var text = "\uFEFFCustomerName,Phone\nLan,0901234567";

        var row = Assert.Single(CustomerCsv.Read(text));

        Assert.Equal("Lan", row.CustomerName);
    }

    [Fact]
    public void Missing_optional_columns_read_as_empty()
    {
        var text = "CustomerName\nLan";

        var row = Assert.Single(CustomerCsv.Read(text));

        Assert.Null(row.Email);
        Assert.Null(row.Phone);
        Assert.Null(row.CustomerType);
    }

    [Fact]
    public void A_file_without_the_name_column_is_rejected()
    {
        var error = Assert.Throws<BusinessException>(() => CustomerCsv.Read("Email,Phone\nA@b.c,090"));

        Assert.Equal("Validation_ImportHeader", error.MessageKey);
    }

    [Fact]
    public void An_empty_file_is_rejected()
    {
        Assert.Throws<BusinessException>(() => CustomerCsv.Read(string.Empty));
    }

    [Fact]
    public void The_template_can_be_read_back_and_carries_the_required_header()
    {
        var rows = CustomerCsv.Read(CustomerCsv.Template());

        Assert.Equal(2, rows.Count);
        Assert.Equal("Business", rows[0].CustomerType);
        Assert.Equal("Female", rows[1].Gender);
    }
}
