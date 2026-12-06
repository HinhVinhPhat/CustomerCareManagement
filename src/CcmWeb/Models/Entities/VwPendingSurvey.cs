using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwPendingSurvey
{
    public int CareId { get; set; }

    public int CustomerId { get; set; }

    public string CustomerName { get; set; } = null!;

    public string? Email { get; set; }

    public string CareType { get; set; } = null!;

    public DateOnly? EventDate { get; set; }

    public int? EmployeeId { get; set; }

    public string? EmployeeName { get; set; }
}
