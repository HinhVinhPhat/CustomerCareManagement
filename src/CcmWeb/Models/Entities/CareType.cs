using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class CareType
{
    public int CareTypeId { get; set; }

    public string TypeName { get; set; } = null!;

    public bool RequiresSurvey { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    public virtual ICollection<CareRule> CareRules { get; set; } = new List<CareRule>();

    public virtual ICollection<Care> Cares { get; set; } = new List<Care>();
}
