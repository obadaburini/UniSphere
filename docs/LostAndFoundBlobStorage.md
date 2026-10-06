# Lost & Found image storage

New uploads use `ILostAndFoundImageStorage` backed by `IBlobStorageService`.
The existing `ImagePath` column stores `blob/items/<guid>.jpg` or
`blob/private/<guid>.jpg`, never an account URL, local path, or SAS token.
No database schema migration is required.

The `AzureBlobStorage:AccountName` and `AzureBlobStorage:ContainerName` settings
select the account and container (defaults: `unispheretrainingstorage` and
`lost-found-images`). Optional deployment overrides are
`BlobStorage__ServiceUri` and `BlobStorage__ContainerName`.
The application does not create containers or change their private access level.

Authentication uses `DefaultAzureCredential`. Enable the hosting application's
managed identity and grant it **Storage Blob Data Contributor** on this container.
For local development, sign into Azure CLI or Visual Studio with an identity
granted the same role. Local launch profiles set `AZURE_TOKEN_CREDENTIALS` to
`AzureCliCredential`, so `DefaultAzureCredential` uses the verified CLI login
without probing Managed Identity or selecting a different IDE account.
Restart Visual Studio/the terminal after installing Azure CLI: the application
process must inherit a PATH containing the CLI directory. A successful `az login`
in a newer terminal does not update an already-running IDE's PATH.
When launching without a profile, set this variable in that development process
if CLI authentication is desired. Deployment retains the default credential chain.
Storage networking/firewall rules must allow the server.
No account key or SAS configuration is needed.

Browsers request images by report ID from MVC, using the existing session and
role authorization. Ordinary available items are readable by students and
SuperAdmins; the admin image route also allows LostFoundAdmins and delivered
items. Card photos remain behind the existing admin-only `CardImage` endpoint.
Ordinary blob image responses use `Cache-Control: private, no-cache` and the
Azure blob ETag. Browsers may retain bytes, but every reuse must pass MVC
authorization and current item visibility checks, then revalidate with Azure.
A matching `If-None-Match` returns 304 without downloading the blob body.
Stale validators return the current image. Single strong/weak validators are
supported; malformed, wildcard, or multiple validators safely fall back to 200.
Card photos and legacy local files retain `no-store`. Blob names are not browser URLs.

The previous image path used `DownloadContentAsync(...).Content.ToArray()` and
`File(byte[])`, so MVC waited for the complete Azure download before sending an
image. Combined with `no-store`, this repeated the full download on every visit.
MVC image endpoints now use `DownloadStreamingAsync` and `File(Stream)`; MVC
disposes the stream after sending it. Legacy files also stream. There is no
server-side image cache, metadata preflight, or public/SAS URL. The existing
singleton blob client/credential registration already provided client reuse and
is unchanged. List views already lazy-load images; details load eagerly, so
view markup is unchanged. Upload and OCR byte-array APIs are unchanged.

This identifies and tests avoidable buffering and repeat transfers in the code
path; it is not a live Azure latency benchmark. Initial credential acquisition,
database lookup, Azure response latency, and transfer size still affect cold loads.

Old generated local paths retain a guarded local read/delete fallback. Missing
or unsupported legacy paths return not found. Existing files are not uploaded
automatically: retain them on the application server until a separate backfill
copies them to blobs and updates each record's `ImagePath`. Historical local
images are only available on servers that still have those files.

Regression checks use an in-memory `IBlobStorageService`, exercise the real
Lost & Found storage/workflow/controllers, and do not contact the live container.
Additional checks exercise the real Azure SDK through a fake HTTP transport,
including non-buffered streaming, disposal, 304, 404, and error propagation.
Endpoint checks cover private cache headers, revalidation without body downloads,
replacement images, and authorization/status checks before conditional reads.
Run `dotnet build UniSphere/UniSphere.csproj` and
`dotnet run --project tests/UniSphere.LostAndFoundChecks`.
The latter requires SQL Server LocalDB or `UNISPHERE_CHECK_CONNECTION`.
A deployment smoke test with the configured Azure identity is still necessary.
