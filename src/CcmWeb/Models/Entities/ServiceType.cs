using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class ServiceType
{
    public int ServiceTypeId { get; set; }

    public string TypeName { get; set; } = null!;

    public string? Description { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    public virtual ICollection<ServiceRequest> ServiceRequests { get; set; } = new List<ServiceRequest>();
}
