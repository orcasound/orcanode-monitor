// Copyright (c) Orcanode Monitor contributors
// SPDX-License-Identifier: MIT
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Mono.TextTemplating;
using OrcanodeMonitor.Api;
using OrcanodeMonitor.Data;
using OrcanodeMonitor.Models;
using System.Dynamic;
using System.Net;
using System.Text.Json;

namespace OrcanodeMonitor.Core
{
    public class Fetcher
    {
        private readonly static TimeZoneInfo _pacificTimeZone = TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles");
        private readonly static HttpClient _realHttpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        private static HttpClient _httpClient = _realHttpClient;
        public static HttpClient HttpClient => _httpClient;
        private static string _orcasoundProdSite = "live.orcasound.net";
        private static string _orcasoundFeedsUrlPath = "/api/json/feeds";
        private static DateTime _unixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc);
        private static string _iftttServiceKey = string.Empty;
        public static bool IsReadOnly = false;
        public static bool IsOffline = false;
        public static string IftttServiceKey => _iftttServiceKey;
        private static IConfiguration? _config = null;
        public static string? GetConfig(string key) => _config?[key] ?? null;
        public static void Initialize(IConfiguration config, HttpClient? httpClient)
        {
            _config = config;
            _iftttServiceKey = _config?["IFTTT_SERVICE_KEY"] ?? "<unknown>";
            _httpClient = (httpClient != null) ? httpClient : _realHttpClient;
            MezmoFetcher.Initialize(_httpClient);
        }

        public static void Uninitialize()
        {
            _httpClient = _realHttpClient;
            MezmoFetcher.Uninitialize();
        }

        public static IConfiguration? Configuration => _config;

        /// <summary>
        /// Test for a match between a human-readable name at Orcasound, and
        /// a device name at Duplicity.
        /// </summary>
        /// <param name="name"></param>
        /// <param name="dataplicityName"></param>
        /// <returns></returns>
        private static bool NameMatch(string name, string dataplicityName)
        {
            // Look for the result inside the Dataplicity name.
            if (dataplicityName.Contains(name))
            {
                return true;
            }
            return false;
        }

        /// <summary>
        /// Find a node using the serial number value at Dataplicity.
        /// </summary>
        /// <param name="nodes">Database table to look in and potentially update</param>
        /// <param name="serial">Dataplicity serial number to look for</param>
        /// <param name="connectionStatus">Dataplicity connection status</param>
        /// <returns></returns>
        public static Orcanode? FindOrcanodeByDataplicitySerial(List<Orcanode> nodes, string serial, out OrcanodeOnlineStatus connectionStatus)
        {
            foreach (Orcanode node in nodes)
            {
                if (node.DataplicitySerial == serial)
                {
                    connectionStatus = node.DataplicityConnectionStatus;
                    return node;
                }
            }

            connectionStatus = OrcanodeOnlineStatus.Absent;
            return null;
        }

        /// <summary>
        /// Create a node.
        /// </summary>
        /// <param name="nodeList">Database table to update</param>
        /// <returns></returns>
        private static Orcanode CreateOrcanode(DbSet<Orcanode> nodeList)
        {
            var newNode = new Orcanode()
            {
                ID = Guid.NewGuid().ToString(),
                PartitionValue = 1
            };

            nodeList.Add(newNode);
            return newNode;
        }

        /// <summary>
        /// Finds the first orcanode whose Orcasound feed ID matches the specified feed ID.
        /// </summary>
        /// <param name="nodes">The orcanodes to search.</param>
        /// <param name="feedId">The Orcasound feed ID to match.</param>
        /// <returns>The first matching orcanode, or <see langword="null"/> when no match is found.</returns>
        public static Orcanode? FindOrcanodeByOrcasoundFeedId(List<Orcanode> nodes, string feedId)
        {
            foreach (Orcanode node in nodes)
            {
                if (node.OrcasoundFeedId == feedId)
                {
                    return node;
                }
            }

            return null;
        }

        /// <summary>
        /// Look for an Orcanode by Orcasound name in a list.
        /// </summary>
        /// <param name="nodes">Orcanode list to look in</param>
        /// <param name="orcasoundName">Name to look for</param>
        /// <returns>Node found</returns>
        private static Orcanode? FindOrcanodeByOrcasoundName(List<Orcanode> nodes, string orcasoundName)
        {
            foreach (Orcanode node in nodes)
            {
                if (node.OrcasoundName == orcasoundName)
                {
                    return node;
                }

                // See if we can match a node name derived from dataplicity.
                if (node.OrcasoundName.IsNullOrEmpty() && orcasoundName.Contains(node.DisplayName))
                {
                    node.OrcasoundName = orcasoundName;
                    return node;
                }
            }

            return null;
        }

        /// <summary>
        /// Get Orcasound data
        /// </summary>
        /// <param name="context">Database context</param>
        /// <param name="site">Orcasound site to query</param>
        /// <param name="logger">Logger</param>
        /// <returns>null on error, or JsonElement on success</returns>
        private async static Task<JsonElement?> GetOrcasoundDataAsync(IOrcanodeMonitorContext context, string site, ILogger logger)
        {
            string url = "https://" + site + _orcasoundFeedsUrlPath;
            try
            {
                string json = await _httpClient.GetStringAsync(url);
                if (json.IsNullOrEmpty())
                {
                    // Error.
                    return null;
                }
                dynamic response = JsonSerializer.Deserialize<ExpandoObject>(json);
                if (response == null)
                {
                    // Error.
                    logger.LogError("Couldn't deserialize JSON in GetOrcasoundDataAsync");
                    return null;
                }
                JsonElement dataArray = response.data;
                if (dataArray.ValueKind != JsonValueKind.Array)
                {
                    // Error.
                    logger.LogError("Invalid dataArray kind in GetOrcasoundDataAsync: {DataArrayValueKind}", dataArray.ValueKind);
                    return null;
                }
                return dataArray;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception in GetOrcasoundDataAsync");
                return null;
            }
        }

        private static void UpdateOrcasoundNode(JsonElement feed, List<Orcanode> foundList, List<Orcanode> unfoundList, IOrcanodeMonitorContext context, string site, ILogger logger)
        {
            if (!feed.TryGetProperty("id", out var feedId))
            {
                logger.LogError("Missing id in UpdateOrcasoundNode");
                return;
            }
            if (!feed.TryGetProperty("attributes", out JsonElement attributes))
            {
                logger.LogError("Missing attributes in UpdateOrcasoundNode");
                return;
            }
            if (!attributes.TryGetProperty("name", out var name))
            {
                logger.LogError("Missing name in UpdateOrcasoundNode");
                return;
            }
            string orcasoundName = name.ToString();
            if (!attributes.TryGetProperty("dataplicity_id", out var dataplicity_id))
            {
                logger.LogError("Missing dataplicity_id in UpdateOrcasoundNode");
                return;
            }
            bool hidden = false;
            if (attributes.TryGetProperty("hidden", out var hiddenElement))
            {
                hidden = hiddenElement.GetBoolean();
            }
            string dataplicitySerial = dataplicity_id.ToString();

            // Remove the found node from the unfound list.
            Orcanode? oldListNode = unfoundList.Find(a => a.OrcasoundFeedId == feedId.ToString());
            if (oldListNode != null)
            {
                unfoundList.Remove(oldListNode);
            }

            Orcanode? node = null;
            node = FindOrcanodeByOrcasoundFeedId(foundList, feedId.ToString());
            if (node == null)
            {
                // We didn't used to store the feed ID, only the name, so try again by name.
                Orcanode? possibleNode = FindOrcanodeByOrcasoundName(foundList, orcasoundName);
                if ((possibleNode != null) && possibleNode.OrcasoundFeedId.IsNullOrEmpty())
                {
                    node = possibleNode;
                    oldListNode = unfoundList.Find(a => a.OrcasoundName == orcasoundName);
                    if (oldListNode != null)
                    {
                        unfoundList.Remove(oldListNode);
                    }
                }
            }

            // See if we can find a node by dataplicity ID, so that if a node
            // shows up in dataplicity first and Orcasite later, we don't create a
            // duplicate entry.
            Orcanode? dataplicityNode = null;
            if (!dataplicitySerial.IsNullOrEmpty())
            {
                dataplicityNode = FindOrcanodeByDataplicitySerial(foundList, dataplicitySerial, out OrcanodeOnlineStatus oldStatus);
                if (dataplicityNode != null)
                {
                    unfoundList.Remove(dataplicityNode);
                    if (node == null)
                    {
                        node = dataplicityNode;
                    }
                    else if (node != dataplicityNode)
                    {
                        // We have duplicate nodes to merge. In theory we shouldn't have any
                        // node state for the dataplicity-only node. (TODO: verify this)
                        logger.LogWarning("Merging duplicate nodes for {DataplicitySerial}", node.DataplicitySerial);
                        node.DataplicityDescription = dataplicityNode.DataplicityDescription;
                        node.DataplicityName = dataplicityNode.DataplicityName;
                        node.DataplicityOnline = dataplicityNode.DataplicityOnline;
                        node.AgentVersion = dataplicityNode.AgentVersion;
                        node.DiskCapacity = dataplicityNode.DiskCapacity;
                        node.DiskUsed = dataplicityNode.DiskUsed;
                        node.DataplicityUpgradeAvailable = dataplicityNode.DataplicityUpgradeAvailable;
                        context.Orcanodes.Remove(dataplicityNode);
                    }
                }
            }

            if (node == null)
            {
                node = CreateOrcanode(context.Orcanodes);
                node.OrcasoundName = name.ToString();
            }

            if (!dataplicitySerial.IsNullOrEmpty())
            {
                if (!node.DataplicitySerial.IsNullOrEmpty() && dataplicitySerial != node.DataplicitySerial)
                {
                    // TODO: The orcasound entry for the node changed its dataplicity_id.
                    logger.LogWarning("dataplicity_id changed for {DisplayName} from {OldSerial} to {NewSerial}", node.DisplayName, node.DataplicitySerial, dataplicitySerial);
                }
                node.DataplicitySerial = dataplicitySerial;
            }

            if (node.OrcasoundFeedId != feedId.ToString())
            {
                node.OrcasoundFeedId = feedId.ToString();
            }
            if (!site.IsNullOrEmpty())
            {
                node.OrcasoundHost = site;
            }
            if (orcasoundName != node.OrcasoundName)
            {
                // We just detected a name change.
                node.OrcasoundName = orcasoundName;
            }
            if (attributes.TryGetProperty("node_name", out var nodeName))
            {
                node.S3NodeName = nodeName.ToString();
            }
            if (attributes.TryGetProperty("bucket", out var bucket))
            {
                node.S3Bucket = bucket.ToString();
            }
            if (attributes.TryGetProperty("slug", out var slug))
            {
                node.OrcasoundSlug = slug.ToString();
            }
            if (attributes.TryGetProperty("visible", out var visible))
            {
                node.OrcasoundVisible = visible.GetBoolean();
            }
        }

        /// <summary>
        /// Asynchronously refreshes Orcasound node data for a site by applying feed updates and detaching nodes that are
        /// no longer present in the latest data.
        /// </summary>
        /// <remarks>If feed data is available, Orcasound associations not returned in the latest feed are cleared.</remarks>
        /// <param name="context">The monitor data context used to query and update Orcanode entities.</param>
        /// <param name="site">The site identifier used to retrieve Orcasound feed data.</param>
        /// <param name="foundList">The current collection of discovered nodes to reconcile with the latest feed data.</param>
        /// <param name="logger">The logger used to record diagnostic and operational information.</param>
        /// <returns>A task that represents the asynchronous update operation.</returns>
        private async static Task UpdateOrcasoundDataAsync(IOrcanodeMonitorContext context, string site, List<Orcanode> foundList, ILogger logger)
        {
            // Only reconcile nodes that were previously associated with an Orcasound feed.
            List<Orcanode> unfoundList = foundList.Where(node => !node.OrcasoundFeedId.IsNullOrEmpty()).ToList();

            JsonElement? dataArray = await GetOrcasoundDataAsync(context, site, logger);
            if (dataArray.HasValue)
            {
                foreach (JsonElement feed in dataArray.Value.EnumerateArray())
                {
                    UpdateOrcasoundNode(feed, foundList, unfoundList, context, site, logger);
                }

                // Clear any remaining Orcasound associations while retaining node records and their history.
                foreach (var unfoundNode in unfoundList)
                {
                    unfoundNode.OrcasoundFeedId = string.Empty;
                    unfoundNode.OrcasoundSlug = string.Empty;
                    unfoundNode.OrcasoundName = string.Empty;
                    unfoundNode.OrcasoundHost = string.Empty;
                    unfoundNode.OrcasoundVisible = null;
                }
            }
        }

        /// <summary>
        /// Saves changes to the database if the application is not in read-only mode.
        /// </summary>
        /// <param name="context">The database context to save changes for.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public static async Task SaveChangesAsync(IOrcanodeMonitorContext context)
        {
            if (!IsReadOnly)
            {
                await context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Update the current list of Orcanodes using data from orcasound.net.
        /// </summary>
        /// <param name="context">Database context to update</param>
        /// <param name="logger">Logger</param>
        /// <returns></returns>
        public async static Task UpdateOrcasoundDataAsync(IOrcanodeMonitorContext context, ILogger logger)
        {
            try
            {
                List<Orcanode> foundList = await context.Orcanodes.ToListAsync();

                await UpdateOrcasoundDataAsync(context, _orcasoundProdSite, foundList, logger);

                MonitorState.GetFrom(context).LastUpdatedTimestampUtc = DateTime.UtcNow;
                await SaveChangesAsync(context);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception in UpdateOrcasoundDataAsync");
            }
        }

        /// <summary>
        /// Updates S3 data for all configured orcanode nodes.
        /// </summary>
        /// <remarks>The last-updated timestamp is set to the current UTC time after successful
        /// processing. Exceptions are logged.</remarks>
        /// <param name="context">The monitor context containing the orcanode data.</param>
        /// <param name="logger">The logger used to report update failures.</param>
        /// <returns>A task that represents the asynchronous update operation.</returns>
        public async static Task UpdateS3DataAsync(IOrcanodeMonitorContext context, ILogger logger)
        {
            try
            {
                List<Orcanode> nodes = await context.Orcanodes.ToListAsync();
                foreach (Orcanode node in nodes)
                {
                    if (!node.S3NodeName.IsNullOrEmpty())
                    {
                        await Fetcher.UpdateS3DataAsync(context, node, logger);
                    }
                }

                MonitorState.GetFrom(context).LastUpdatedTimestampUtc = DateTime.UtcNow;
                await SaveChangesAsync(context);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception in UpdateS3DataAsync");
            }
        }

        /// <summary>
        /// Convert a unix timestamp in integer form to a DateTime value in UTC.
        /// </summary>
        /// <param name="unixTimeStamp">Unix timestamp</param>
        /// <returns>DateTime value or null on failure</returns>
        public static DateTime? UnixTimeStampToDateTimeUtc(long unixTimeStamp)
        {
            // A Unix timestamp is a count of seconds past the Unix epoch.
            DateTime dateTime = _unixEpoch.AddSeconds(unixTimeStamp);
            return dateTime;
        }

        /// <summary>
        /// Convert a unix timestamp in integer form to a DateTime value in local time.
        /// </summary>
        /// <param name="unixTimeStamp">Unix timestamp</param>
        /// <returns>DateTime value or null on failure</returns>
        public static DateTime? UnixTimeStampToDateTimeLocal(long unixTimeStamp)
        {
            return UtcToLocalDateTime(UnixTimeStampToDateTimeUtc(unixTimeStamp));
        }

        /// <summary>
        /// Converts a UTC date and time to Pacific local time.
        /// </summary>
        /// <remarks>An unspecified DateTimeKind is treated as UTC before conversion.</remarks>
        /// <param name="utcDateTime">The UTC date and time to convert.</param>
        /// <returns>The converted Pacific local date and time, or <see langword="null"/> if utcDateTime has no value.</returns>
        public static DateTime? UtcToLocalDateTime(DateTime? utcDateTime)
        {
            if (!utcDateTime.HasValue)
            {
                return null;
            }
            if (utcDateTime.Value.Kind == DateTimeKind.Unspecified)
            {
                utcDateTime = DateTime.SpecifyKind(utcDateTime.Value, DateTimeKind.Utc);
            }
            DateTime localDateTime = TimeZoneInfo.ConvertTime(utcDateTime.Value, _pacificTimeZone);
            return localDateTime;
        }

        /// <summary>
        /// Convert a unix timestamp in string form to a DateTime value in UTC.
        /// </summary>
        /// <param name="unixTimeStampString">Unix timestamp string to parse</param>
        /// <returns>DateTime value or null on failure</returns>
        private static DateTime? UnixTimeStampStringToDateTimeUtc(string unixTimeStampString)
        {
            if (!long.TryParse(unixTimeStampString, out var unixTimeStamp))
            {
                return null;
            }

            return UnixTimeStampToDateTimeUtc(unixTimeStamp);
        }

        /// <summary>
        /// Converts a date and time to its Unix timestamp.
        /// </summary>
        /// <remarks>The value is converted to Coordinated Universal Time before calculation.</remarks>
        /// <param name="dateTime">The date and time to convert.</param>
        /// <returns>The number of seconds elapsed since the Unix epoch.</returns>
        public static long DateTimeToUnixTimeStamp(DateTime dateTime)
        {
            DateTime utcTime = dateTime.ToUniversalTime();
            long unixTime = (long)(utcTime - _unixEpoch).TotalSeconds;
            return unixTime;
        }

        public class TimestampResult
        {
            public string UnixTimestampString { get; }
            public DateTimeOffset? Offset { get; }
            public TimestampResult(string unixTimestampString, DateTimeOffset? offset)
            {
                UnixTimestampString = unixTimestampString;
                Offset = offset;
            }
        }

        /// <summary>
        /// Gets the latest S3 timestamp for an Orcanode.
        /// </summary>
        /// <remarks>The timestamp is read from the node's latest.txt object in its S3 bucket.</remarks>
        /// <param name="node">The Orcanode whose S3 timestamp is retrieved.</param>
        /// <param name="updateNode">Whether to update the node's latest recorded timestamp when the S3 object is missing or access is denied.</param>
        /// <param name="logger">The logger used to record S3 retrieval errors.</param>
        /// <returns>A timestamp result when available; otherwise, null.</returns>
        public async static Task<TimestampResult?> GetLatestS3TimestampAsync(Orcanode node, bool updateNode, ILogger logger)
        {
            string url = "https://" + node.S3Bucket + ".s3.amazonaws.com/" + node.S3NodeName + "/latest.txt";
            using HttpResponseMessage response = await _httpClient.GetAsync(url);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                logger.LogError("{NodeName} not found on S3", node.S3NodeName);

                // Absent.
                if (updateNode)
                {
                    node.LatestRecordedUtc = null;
                }
                return null;
            }
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                logger.LogError("{NodeName} got access denied on S3", node.S3NodeName);

                // Access denied.
                if (updateNode)
                {
                    node.LatestRecordedUtc = DateTime.MinValue;
                }
                return null;
            }
            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("{NodeName} got status {StatusCode} on S3", node.S3NodeName, response.StatusCode);

                return null;
            }

            string content = await response.Content.ReadAsStringAsync();
            string unixTimestampString = content.TrimEnd();
            var result = new TimestampResult(unixTimestampString, response.Content.Headers.LastModified);
            return result;
        }

        /// <summary>
        /// Update the timestamps for a given Orcanode by querying files on S3.
        /// </summary>
        /// <param name="context">Database context</param>
        /// <param name="node">Orcanode to update</param>
        /// <param name="logger">Logger</param>
        /// <returns></returns>
        public async static Task UpdateS3DataAsync(IOrcanodeMonitorContext context, Orcanode node, ILogger logger)
        {
            OrcanodeOnlineStatus oldStatus = node.S3StreamStatus;
            TimestampResult? result = await GetLatestS3TimestampAsync(node, true, logger);
            if (result == null)
            {
                OrcanodeOnlineStatus newStatus = node.S3StreamStatus;
                if (newStatus != oldStatus)
                {
                    // Log event if it just went absent. Other events will be logged
                    // inside the call to UpdateManifestTimestampAsync() below.
                    AddHydrophoneStreamStatusEvent(context, logger, node, null);
                }
                return;
            }
            string unixTimestampString = result.UnixTimestampString;
            DateTime? latestRecorded = UnixTimeStampStringToDateTimeUtc(unixTimestampString);
            if (latestRecorded.HasValue)
            {
                node.LatestRecordedUtc = latestRecorded?.ToUniversalTime();

                DateTimeOffset? offset = result.Offset;
                if (offset.HasValue)
                {
                    node.LatestUploadedUtc = offset.Value.UtcDateTime;
                }
            }

            await UpdateManifestTimestampAsync(context, node, unixTimestampString, logger);
        }

        /// <summary>
        /// Get a list of the most recent events in order from most to least recent,
        /// up to a maximum of 'limit' events.
        /// </summary>
        /// <param name="context">Database context</param>
        /// <param name="limit">Maximum number of events to return</param>
        /// <returns>List of events</returns>
        public static async Task<List<OrcanodeEvent>> GetEventsAsync(IOrcanodeMonitorContext context, int limit)
        {
            List<OrcanodeEvent> orcanodeEvents = await context.OrcanodeEvents.OrderByDescending(e => e.DateTimeUtc).Take(limit).ToListAsync();
            return orcanodeEvents;
        }

        /// <summary>
        /// Get recent events.
        /// </summary>
        /// <param name="context">Database context</param>
        /// <param name="since">Time to get events since</param>
        /// <param name="logger">Logger</param>
        /// <returns>null on error, or list of events on success</returns>
        public static async Task<List<OrcanodeEvent>?> GetRecentEventsAsync(IOrcanodeMonitorContext context, DateTime since, ILogger logger)
        {
            try
            {
                List<OrcanodeEvent> events = await context.OrcanodeEvents.Where(e => e.DateTimeUtc >= since).OrderByDescending(e => e.DateTimeUtc).ToListAsync();
                return events;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to fetch recent events");
                return null;
            }
        }

        /// <summary>
        /// Adds the earliest matching event older than the specified date to a collection.
        /// </summary>
        /// <param name="orcanodeEvents">The collection of events to update.</param>
        /// <param name="events">The events to search for an older matching event.</param>
        /// <param name="since">The date before which an event is considered.</param>
        /// <param name="type">The event type to match.</param>
        /// <returns>The updated collection ordered by descending event date.</returns>
        private static List<OrcanodeEvent> AddOlderEvent(List<OrcanodeEvent> orcanodeEvents, List<OrcanodeEvent> events, DateTime since, string type)
        {
            OrcanodeEvent? olderEvent = events.Where(e => (e.DateTimeUtc < since) && (e.Type == type)).FirstOrDefault();
            if (olderEvent == null)
            {
                return orcanodeEvents;
            }
            else
            {
                return orcanodeEvents.Append(olderEvent).OrderByDescending(e => e.DateTimeUtc).ToList();
            }
        }

        /// <summary>
        /// Get recent events for a node.
        /// </summary>
        /// <param name="context">database context</param>
        /// <param name="id">ID of node to get events for</param>
        /// <param name="since">UTC time to get events since</param>
        /// <param name="logger">Logger</param>
        /// <returns>null on error, or list of events on success</returns>
        public static async Task<List<OrcanodeEvent>?> GetRecentEventsForNodeAsync(IOrcanodeMonitorContext context, string id, DateTime since, ILogger logger)
        {
            try
            {
                List<OrcanodeEvent> events = await context.OrcanodeEvents.Where(e => e.OrcanodeId == id).OrderByDescending(e => e.DateTimeUtc).ToListAsync();
                List<OrcanodeEvent> orcanodeEvents = events.Where(e => e.DateTimeUtc >= since).ToList();

                // Add one older event per type we can filter on.
                orcanodeEvents = AddOlderEvent(orcanodeEvents, events, since, OrcanodeEventTypes.HydrophoneStream);
                orcanodeEvents = AddOlderEvent(orcanodeEvents, events, since, OrcanodeEventTypes.DataplicityConnection);
                orcanodeEvents = AddOlderEvent(orcanodeEvents, events, since, OrcanodeEventTypes.SocketXPConnection);
                orcanodeEvents = AddOlderEvent(orcanodeEvents, events, since, OrcanodeEventTypes.MezmoLogging);

                return orcanodeEvents;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to fetch events for node {NodeId}", id);
                return null;
            }
        }

        /// <summary>
        /// Get recent detections.
        /// </summary>
        /// <param name="logger">Logger</param>
        /// <param name="since">Optional start time; if provided, paginate to return all detections since this time</param>
        /// <returns>null on error, or list of detections on success</returns>
        public static async Task<List<OrcasiteDetection>?> GetRecentDetectionsAsync(ILogger logger, DateTime? since = null)
        {
            string site = _orcasoundProdSite;
            const int pageLimit = 100;
            int offset = 0;
            var allDetections = new List<OrcasiteDetection>();
            string fields = "id%2Cplaylist_timestamp%2Cplayer_offset%2Ctimestamp%2Cdescription%2Csource%2Ccategory%2Cfeed_id%2Cidempotency_key";

            try
            {
                while (true)
                {
                    string url = $"https://{site}/api/json/detections?page%5Blimit%5D={pageLimit}&page%5Boffset%5D={offset}&fields%5Bdetection%5D={fields}";

                    string jsonString = await _httpClient.GetStringAsync(url);
                    if (jsonString.IsNullOrEmpty())
                    {
                        break;
                    }

                    var response = JsonSerializer.Deserialize<DetectionResponse>(
                        jsonString,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                    );
                    if (response?.Data == null || response.Data.Count == 0)
                    {
                        break;
                    }

                    List<OrcasiteDetection> pageDetections =
                        response.Data.Select(d => new OrcasiteDetection
                        {
                            ID = d.Id,
                            NodeID = d.Attributes?.FeedId ?? string.Empty,
                            Timestamp = d.Attributes?.Timestamp ?? default,
                            Source = d.Attributes?.Source ?? string.Empty,
                            Description = d.Attributes?.Description ?? string.Empty,
                            OrcasiteCategory = d.Attributes?.Category ?? string.Empty,
                            IdempotencyKey = d.Attributes?.IdempotencyKey ?? string.Empty,
                        }).ToList();

                    // Determine whether we have gone past the 'since' boundary.
                    // Orcasite does not guarantee that the entries are sorted by timestamp, so keep going
                    // until we don't get any more in range.
                    bool reachedBeforeSince = since.HasValue && pageDetections.All(d => d.Timestamp < since.Value);

                    allDetections.AddRange(since.HasValue
                        ? pageDetections.Where(d => d.Timestamp >= since.Value)
                        : pageDetections);

                    bool isUnboundedFetch = !since.HasValue;          // No time bound specified: only return one page.
                    bool hasReachedTimeLimit = reachedBeforeSince;     // Current page contains records before 'since'.
                    bool isLastPage = response.Data.Count < pageLimit; // Fewer records than requested: no more pages.
                    if (isUnboundedFetch || hasReachedTimeLimit || isLastPage)
                    {
                        break;
                    }

                    offset += pageLimit;
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception in GetRecentDetectionsAsync");
                return null;
            }

            return allDetections;
        }

        /// <summary>
        /// Get recent detections for a node.
        /// </summary>
        /// <param name="feedId">Orcasound feed ID of node to get detections for</param>
        /// <param name="logger">Logger</param>
        /// <param name="since">Optional start time; if provided, paginate to return all detections since this time</param>
        /// <returns>null on error, or list of detections on success</returns>
        public static async Task<List<OrcasiteDetection>?> GetRecentDetectionsForNodeAsync(string feedId, ILogger logger, DateTime? since = null)
        {
            string site = _orcasoundProdSite;
            const int pageLimit = 100;
            int offset = 0;
            var allDetections = new List<OrcasiteDetection>();
            string fields = "id%2Cplaylist_timestamp%2Cplayer_offset%2Ctimestamp%2Cdescription%2Csource%2Ccategory%2Cfeed_id%2Cidempotency_key";

            try
            {
                while (true)
                {
                    string url = $"https://{site}/api/json/detections?page%5Blimit%5D={pageLimit}&page%5Boffset%5D={offset}&fields%5Bdetection%5D={fields}&filter[feed_id]={feedId}";

                    string jsonString = await _httpClient.GetStringAsync(url);
                    if (jsonString.IsNullOrEmpty())
                    {
                        break;
                    }

                    var response = JsonSerializer.Deserialize<DetectionResponse>(
                        jsonString,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
                    );
                    if (response?.Data == null || response.Data.Count == 0)
                    {
                        break;
                    }

                    List<OrcasiteDetection> pageDetections =
                        response.Data.Select(d => new OrcasiteDetection
                        {
                            ID = d.Id,
                            NodeID = d.Attributes?.FeedId ?? string.Empty,
                            Timestamp = d.Attributes?.Timestamp ?? default,
                            Source = d.Attributes?.Source ?? string.Empty,
                            Description = d.Attributes?.Description ?? string.Empty,
                            OrcasiteCategory = d.Attributes?.Category ?? string.Empty,
                            IdempotencyKey = d.Attributes?.IdempotencyKey ?? string.Empty,
                        }).ToList();

                    // Determine whether we have gone past the 'since' boundary.
                    // Orcasite does not guarantee that the entries are sorted by timestamp, so keep going
                    // until we don't get any more in range.
                    bool reachedBeforeSince = since.HasValue && pageDetections.All(d => d.Timestamp < since.Value);

                    allDetections.AddRange(since.HasValue
                        ? pageDetections.Where(d => d.Timestamp >= since.Value)
                        : pageDetections);

                    bool isUnboundedFetch = !since.HasValue;          // No time bound specified: only return one page.
                    bool hasReachedTimeLimit = reachedBeforeSince;     // Current page contains records before 'since'.
                    bool isLastPage = response.Data.Count < pageLimit; // Fewer records than requested: no more pages.
                    if (isUnboundedFetch || hasReachedTimeLimit || isLastPage)
                    {
                        break;
                    }

                    offset += pageLimit;
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Exception in GetRecentDetectionsForNodeAsync");
                return null;
            }

            return allDetections;
        }

        public static void AddOrcanodeEvent(IOrcanodeMonitorContext context, ILogger logger, Orcanode node, string type, string value, string? url = null)
        {
            logger.LogInformation("Orcanode event: {DisplayName} {Type} {Value}", node.DisplayName, type, value);
            var orcanodeEvent = new OrcanodeEvent(node, type, value, DateTime.UtcNow, url);
            context.OrcanodeEvents.Add(orcanodeEvent);
        }

        private static void AddHydrophoneStreamStatusEvent(IOrcanodeMonitorContext context, ILogger logger, Orcanode node, string? url)
        {
            string value = node.OrcasoundOnlineStatusString;
            AddOrcanodeEvent(context, logger, node, OrcanodeEventTypes.HydrophoneStream, value, url);
        }

        /// <summary>
        /// Retrieves the latest available audio sample for an Orcanode.
        /// </summary>
        /// <remarks>Penultimate .ts segment references are used when recent manifest entries may not yet
        /// be available.</remarks>
        /// <param name="node">The Orcanode whose audio sample is retrieved.</param>
        /// <param name="unixTimestampString">The Unix timestamp identifying the HLS manifest.</param>
        /// <param name="updateNode">Whether to update the node's manifest and last-checked timestamps.</param>
        /// <param name="logger">The logger used while retrieving the audio sample.</param>
        /// <returns>The latest available frequency information, or <see langword="null"/> when the manifest or audio sample is
        /// unavailable.</returns>
        public async static Task<FrequencyInfo?> GetLatestAudioSampleAsync(Orcanode node, string unixTimestampString, bool updateNode, ILogger logger)
        {
            string url = "https://" + node.S3Bucket + ".s3.amazonaws.com/" + node.S3NodeName + "/hls/" + unixTimestampString + "/live.m3u8";
            using HttpResponseMessage response = await _httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                if (updateNode)
                {
                    // Set the manifest updated time to be old, since it would be the timestamp of the
                    // previous manifest file. The actual value doesn't matter, just that it's older than
                    // MaxUploadDelay ago so the stream will appear as offline.
                    node.ManifestUpdatedUtc = DateTime.MinValue;
                    node.LastCheckedUtc = DateTime.UtcNow;
                }
                return null;
            }

            DateTimeOffset? offset = response.Content.Headers.LastModified;
            if (!offset.HasValue)
            {
                if (updateNode)
                {
                    node.LastCheckedUtc = DateTime.UtcNow;
                }
                return null;
            }

            if (updateNode)
            {
                node.ManifestUpdatedUtc = offset.Value.UtcDateTime;
                node.LastCheckedUtc = DateTime.UtcNow;
            }

            // Download manifest.
            Uri baseUri = new Uri(url);
            string manifestContent = await _httpClient.GetStringAsync(url);

            // Get a recent filename in the manifest.
            // Sometimes the manifest is updated before the file is actually available,
            // so we try to get the penultimate .ts file in the manifest.
            string[] lines = manifestContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            int lineNumber = lines.Count();
            lineNumber = (lineNumber > 3) ? lineNumber - 3 : lineNumber - 1;
            string lastLine = lines[lineNumber];
            while (lineNumber > 0 && lastLine.StartsWith('#'))
            {
                // This is metadata not a filename, so back up a line.
                lineNumber--;
                lastLine = lines[lineNumber];
            }
            Uri newUri = new Uri(baseUri, lastLine);
            return await GetExactAudioSampleAsync(node, newUri, logger);
        }

        /// <summary>
        /// Retrieves the last modified date of a resource via HTTP HEAD request.
        /// </summary>
        /// <param name="uri">The URI of the resource to check.</param>
        /// <returns>The last modified date in UTC, or null if not available.</returns>
        public async static Task<DateTime?> GetLastModifiedAsync(Uri uri)
        {
            using var headRequest = new HttpRequestMessage(HttpMethod.Head, uri);
            using var headResponse = await _httpClient.SendAsync(headRequest);
            DateTime? lastModified = headResponse.Content.Headers.LastModified?.UtcDateTime;
            return lastModified;
        }

        /// <summary>
        /// Gets and analyzes an exact audio sample for an Orcanode.
        /// </summary>
        /// <param name="node">The Orcanode whose stream status is used during audio analysis.</param>
        /// <param name="uri">The URI of the audio stream to analyze.</param>
        /// <param name="logger">The logger used to record errors encountered while retrieving or analyzing the audio stream.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains the analyzed frequency
        /// information, or null if the audio sample could not be retrieved or analyzed.</returns>
        public async static Task<FrequencyInfo?> GetExactAudioSampleAsync(Orcanode node, Uri uri, ILogger logger)
        {
            OrcanodeOnlineStatus oldStatus = node.S3StreamStatus;

            try
            {
                using Stream stream = await _httpClient.GetStreamAsync(uri);
#if true
                FrequencyInfo frequencyInfo = await FfmpegCoreAnalyzer.AnalyzeAudioStreamAsync(stream, oldStatus);
#else
                FrequencyInfo frequencyInfo = await FfmpegCoreAnalyzer.AnalyzeFileAsync("output-2channels.wav", oldStatus);
#endif
                frequencyInfo.AudioSampleUrl = uri.AbsoluteUri;
                return frequencyInfo;
            }
            catch (Exception ex)
            {
                // We couldn't fetch the stream audio so could not update the
                // audio standard deviation. Just ignore this for now.
                logger.LogError(ex, "Exception in GetExactAudioSampleAsync");
            }
            return null;
        }

        /// <summary>
        /// Update the ManifestUpdated timestamp for a given Orcanode by querying S3.
        /// </summary>
        /// <param name="context">Database context</param>
        /// <param name="node">Orcanode to update</param>
        /// <param name="unixTimestampString">Value in the latest.txt file</param>
        /// <param name="logger">Logger</param>
        /// <returns></returns>
        public async static Task UpdateManifestTimestampAsync(IOrcanodeMonitorContext context, Orcanode node, string unixTimestampString, ILogger logger)
        {
            OrcanodeOnlineStatus oldStatus = node.S3StreamStatus;

            FrequencyInfo? frequencyInfo = await GetLatestAudioSampleAsync(node, unixTimestampString, true, logger);
            if (frequencyInfo != null)
            {
                node.AudioStreamStatus = frequencyInfo.Status;

                // Compute an exponential weighted moving average of the non-hum decibel level.
                double newValue = frequencyInfo.GetAverageNonHumDecibels();
                if (node.DecibelLevel == null || node.DecibelLevel == double.NegativeInfinity)
                {
                    node.DecibelLevel = newValue;
                }
                else
                {
                    // Let it be a moving average across a day.
                    double alpha = 1.0 / PeriodicTasks.PollsPerDay;
                    node.DecibelLevel = (alpha * newValue) + ((1 - alpha) * node.DecibelLevel);
                }

                // Do the same for the hum decibel level.
                newValue = frequencyInfo.GetAverageHumDecibels();
                if (node.HumDecibelLevel == null || node.HumDecibelLevel == double.NegativeInfinity)
                {
                    node.HumDecibelLevel = newValue;
                }
                else
                {
                    // Let it be a moving average across a day.
                    double alpha = 1.0 / PeriodicTasks.PollsPerDay;
                    node.HumDecibelLevel = (alpha * newValue) + ((1 - alpha) * node.HumDecibelLevel);
                }
            }
            node.AudioStandardDeviation = 0.0;

            OrcanodeOnlineStatus newStatus = node.S3StreamStatus;
            if (newStatus != oldStatus)
            {
                AddHydrophoneStreamStatusEvent(context, logger, node, frequencyInfo?.AudioSampleUrl);
            }
        }

        /// <summary>
        /// Check whether a request includes the correct IFTTT-Service-Key value.
        /// </summary>
        /// <param name="request">HTTP request received</param>
        /// <returns>null on success, ObjectResult if failed</returns>
        public static ErrorResponse? CheckIftttServiceKey(HttpRequest request)
        {
            if (request.Headers.TryGetValue("IFTTT-Service-Key", out var values) &&
                values.Any())
            {
                string value = values.First() ?? String.Empty;
                if (value == Fetcher.IftttServiceKey)
                {
                    return null;
                }
            }
            string errorMessage = "Unauthorized access";
            var errorResponse = new ErrorResponse
            {
                Errors = new List<ErrorItem>
                {
                    new ErrorItem { Message = errorMessage }
                }
            };
            return errorResponse;
        }
    }
}
