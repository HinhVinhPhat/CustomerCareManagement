using System;
using System.Collections.Generic;

namespace CcmWeb.Models.Entities;

public partial class CustomerSurvey
{
    public int SurveyId { get; set; }

    public int CustomerId { get; set; }

    public int? CareId { get; set; }

    public int? FeedbackId { get; set; }

    public int? ServiceRequestId { get; set; }

    public byte CsatScore { get; set; }

    public byte? NpsScore { get; set; }

    public string? Comment { get; set; }

    public string Channel { get; set; } = null!;

    public int? SubmittedByEmployeeId { get; set; }

    public DateTime SubmittedTime { get; set; }

    public virtual Care? Care { get; set; }

    public virtual Customer Customer { get; set; } = null!;

    public virtual Feedback? Feedback { get; set; }

    public virtual ServiceRequest? ServiceRequest { get; set; }

    public virtual Employee? SubmittedByEmployee { get; set; }
}
