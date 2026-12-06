using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwSatisfactionScore
{
    public int CustomerId { get; set; }

    public DateOnly? EventDate { get; set; }

    public byte? Csat { get; set; }

    public byte? Nps { get; set; }

    public string Source { get; set; } = null!;

    public int? EmployeeId { get; set; }
}
