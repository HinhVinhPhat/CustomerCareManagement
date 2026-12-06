using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class CarePolicy
{
    public string Tier { get; set; } = null!;

    public int MaxDaysWithoutCare { get; set; }
}
