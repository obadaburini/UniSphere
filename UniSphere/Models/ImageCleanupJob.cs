namespace UniSphere.Models;

// Storage keys only; no image bytes or student data are retained here.
public sealed class ImageCleanupJob
{
    public long Id { get; set; }
    public string ImagePath { get; set; } = "";
    public DateTimeOffset NotBeforeUtc { get; set; }
    public int Attempts { get; set; }
    public bool UploadCompleted { get; set; } = true;
    public bool DeletionClaimed { get; set; }
}
