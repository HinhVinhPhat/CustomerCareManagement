using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class SlaPolicy
{
    public byte Priority { get; set; }

    public int FirstResponseHours { get; set; }

    public int ResolveHours { get; set; }

    public virtual ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();
}
