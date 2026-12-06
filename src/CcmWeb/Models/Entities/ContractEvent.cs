using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class ContractEvent
{
    public long EventId { get; set; }

    public int ContractId { get; set; }

    public DateTime EventTime { get; set; }

    public string EventType { get; set; } = null!;

    public string ActorType { get; set; } = null!;

    public int? ActorEmployeeId { get; set; }

    public int? ActorCustomerId { get; set; }

    public string? Detail { get; set; }

    public virtual Customer? ActorCustomer { get; set; }

    public virtual Employee? ActorEmployee { get; set; }

    public virtual Contract Contract { get; set; } = null!;
}
