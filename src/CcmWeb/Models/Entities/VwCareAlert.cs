using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class VwCareAlert
{
    public int? EmployeeId { get; set; }

    public string AlertType { get; set; } = null!;

    public string RefTable { get; set; } = null!;

    public int RefId { get; set; }

    public DateOnly? AlertDate { get; set; }

    public byte? Level { get; set; }
}
