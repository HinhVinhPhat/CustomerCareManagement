using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class ChatPolicy
{
    public byte PolicyId { get; set; }

    public int FirstResponseHours { get; set; }

    public int EscalateHours { get; set; }
}
