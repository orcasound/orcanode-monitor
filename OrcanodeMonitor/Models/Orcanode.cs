// Copyright (c) Orcanode Monitor contributors
// SPDX-License-Identifier: MIT

using Microsoft.IdentityModel.Tokens;
using OrcanodeMonitor.Core;
using System.Text.Json.Serialization;

namespace OrcanodeMonitor.Models
{
    public enum OrcanodeOnlineStatus
    {
        Absent = 0,
        Offline,
        Online,
        Unintelligible,
        Hidden,
        Unauthorized,
        NoView,
        Silent,
        Unstable,
        Lagged,
        Unknown, // Used when the status is unknown due to missing information.
    }
    public enum OrcanodeUpgradeStatus
    {
        Unknown = 0,
        UpToDate = 1,
        UpgradeAvailable
    }

    public class OrcanodeIftttDTO
    {
        public OrcanodeIftttDTO(string id, string displayName)
        {
            ID = id;
            DisplayName = displayName;
        }
        [JsonPropertyName("ID")]
        public string ID { get; private set; }
        [JsonPropertyName("display_name")]
        public string DisplayName { get; private set; }
        public override string ToString() => DisplayName;
    }

    public class Orcanode
    {
        const int _defaultMaxUploadDelayMinutes = 2;

        public Orcanode()
        {
            // Initialize reference types.
            ID = string.Empty;
            OrcasoundName = string.Empty;
            OrcasoundSlug = string.Empty;
            OrcasoundFeedId = string.Empty;
            OrcasoundHost = string.Empty;
            S3Bucket = string.Empty;
            S3NodeName = string.Empty;
            AgentVersion = string.Empty;
            DataplicityDescription = string.Empty;
            DataplicityName = string.Empty;
            DataplicitySerial = string.Empty;
            SocketXPAgentVersion = string.Empty;
            SocketXPDeviceId = string.Empty;
            SocketXPDeviceStatus = string.Empty;
            SocketXPKernelVersion = string.Empty;
            OrcaHelloId = string.Empty;
            PodsAIId = string.Empty;
            PartitionValue = 1;
            MezmoLogSize = 0;
            MezmoViewId = string.Empty;
            DecibelLevel = 0;
            HumDecibelLevel = 0;
            OrcaHelloInferenceImage = string.Empty;
            PodsAIInferenceImage = string.Empty;
        }

        #region persisted
        // Persisted fields.

        /// <summary>
        /// Database key field. This is NOT the dataplicity serial GUID, since a node might first be
        /// detected via another mechanism before we get the dataplicity serial GUID.  Nor is it
        /// the Orcasound feed id, since a node is typically detected by dataplicity first when
        /// no Orcasound feed id exists.
        /// </summary>

        public string ID { get; set; }

        /// <summary>
        /// Human-readable name at Orcasound.
        /// </summary>
        public string OrcasoundName { get; set; }

        /// <summary>
        /// The "id" field from the Orcasound feeds API.
        /// </summary>
        public string OrcasoundFeedId { get; set; }

        /// <summary>
        /// The URI path component from the "node_name" field obtained from orcasound.net.
        /// </summary>
        public string S3NodeName { get; set; }

        /// <summary>
        /// The hostname component from the "bucket" field obtained from orcasound.net
        /// </summary>
        public string S3Bucket { get; set; }

        /// <summary>
        /// The URI path component from the "slug" field obtained from orcasound.net.
        /// </summary>
        public string OrcasoundSlug { get; set; }

        /// <summary>
        /// Value in the S3 latest.txt file, as a UTC DateTime.
        /// </summary>
        public DateTime? LatestRecordedUtc { get; set; }

        /// <summary>
        /// The "serial" at Dataplicity.
        /// </summary>
        public string DataplicitySerial { get; set; }

        /// <summary>
        /// Last modified timestamp on the S3 latest.txt file, in UTC.
        /// </summary>
        public DateTime? LatestUploadedUtc { get; set; }

        /// <summary>
        /// Last modified timestamp on the S3 manifest file, in UTC.
        /// </summary>
        public DateTime? ManifestUpdatedUtc { get; set; }

        /// <summary>
        /// Last time the S3 instance was queried, in UTC.
        /// </summary>
        public DateTime? LastCheckedUtc { get; set; }

        /// <summary>
        /// The name of the node at Dataplicity.
        /// </summary>
        public string DataplicityName { get; set; }

        /// <summary>
        /// The description at Dataplicity.
        /// </summary>
        public string DataplicityDescription { get; set; }

        /// <summary>
        /// The agent version as reported by Dataplicity.
        /// </summary>
        public string AgentVersion { get; set; }

        /// <summary>
        /// The SD card capacity in bytes.
        /// </summary>
        public long DiskCapacity { get; set; }

        /// <summary>
        /// The SD card used value in bytes.
        /// </summary>
        public long DiskUsed { get; set; }

        /// <summary>
        /// Whether Dataplicity believes the node is online.
        /// </summary>
        public bool? DataplicityOnline { get; set; }

        /// <summary>
        /// Whether a Dataplicity upgrade is available for the node, as reported by Dataplicity.
        /// </summary>
        public bool? DataplicityUpgradeAvailable { get; set; }

        public double? AudioStandardDeviation { get; set; }

        /// <summary>
        /// Measure of real volume.  Negative infinity is absolute silence.
        /// </summary>
        public double? DecibelLevel { get; set; }

        /// <summary>
        /// Measure of hum volume. Negative infinity is absolute silence.
        /// </summary>
        public double? HumDecibelLevel { get; set; }

        /// <summary>
        /// Whether the node is visible on the orcasound website.
        /// </summary>
        public bool? OrcasoundVisible { get; set; }

        /// <summary>
        /// The name of the OrcaHello InferenceSystem pod for this node.
        /// </summary>
        public string OrcaHelloId { get; set; }

        /// <summary>
        /// The name of the PODS-AI InferenceSystem pod for this node.
        /// </summary>
        public string PodsAIId { get; set; }

        /// <summary>
        /// How far behind the OrcaHello inference pod is.
        /// </summary>
        public TimeSpan? OrcaHelloInferencePodLag { get; set; }

        /// <summary>
        /// How far behind the PODS-AI inference pod is.
        /// </summary>
        public TimeSpan? PodsAIInferencePodLag { get; set; }

        /// <summary>
        /// Whether the OrcaHello InferenceSystem pod is ready.
        /// </summary>
        public bool? OrcaHelloInferencePodReady { get; set; }

        /// <summary>
        /// Whether the PODS-AI InferenceSystem pod is ready.
        /// </summary>
        public bool? PodsAIInferencePodReady { get; set; }

        /// <summary>
        /// The name of the OrcaHello InferenceSystem image for this node.
        /// </summary>
        public string OrcaHelloInferenceImage { get; set; }

        /// <summary>
        /// The name of the PODS-AI InferenceSystem image for this node.
        /// </summary>
        public string PodsAIInferenceImage { get; set; }

        /// <summary>
        /// The OrcaHello InferenceSystem pod restart count for this node.
        /// </summary>
        public int? OrcaHelloInferenceRestartCount { get; set; }

        /// <summary>
        /// The PODS-AI InferenceSystem pod restart count for this node.
        /// </summary>
        public int? PodsAIInferenceRestartCount { get; set; }

        /// <summary>
        /// The time when the OrcaHello inference pod was started.
        /// </summary>
        public DateTime? OrcaHelloInferencePodRunningSince { get; set; }

        /// <summary>
        /// The time when the PODS-AI inference pod was started.
        /// </summary>
        public DateTime? PodsAIInferencePodRunningSince { get; set; }

        /// <summary>
        /// Partition key fixed value.
        /// </summary>
        public int PartitionValue { get; set; }

        /// <summary>
        /// Audio stream status of most recent sample (defaults to absent).
        /// </summary>
        public OrcanodeOnlineStatus? AudioStreamStatus { get; set; }

        /// <summary>
        /// Orcasound site host (defaults to empty).
        /// </summary>
        public string OrcasoundHost { get; set; }

        /// <summary>
        /// Mezmo view ID.
        /// </summary>
        public string MezmoViewId { get; set; }

        /// <summary>
        /// Mezmo log size.
        /// </summary>
        public int? MezmoLogSize { get; set; }

        /// <summary>
        /// The "DeviceId" at SocketXP.
        /// </summary>
        public string SocketXPDeviceId { get; set; }

        /// <summary>
        /// The "DeviceStatus" at SocketXP.
        /// </summary>
        public string SocketXPDeviceStatus { get; set; }

        /// <summary>
        /// The "AgentVersion" as reported by SocketXP.
        /// </summary>
        public string SocketXPAgentVersion { get; set; }

        /// <summary>
        /// The "SysKernelVersion" as reported by SocketXP.
        /// </summary>
        public string SocketXPKernelVersion { get; set; }

        #endregion persisted

        #region derived

        public string HumDecibelLevelForDisplay
        {
            get
            {
                if (HumDecibelLevel == null || HumDecibelLevel == double.NegativeInfinity)
                {
                    return "N/A";
                }
                return ((int)Math.Round(HumDecibelLevel ?? double.NegativeInfinity)).ToString();
            }
        }

        public string RealDecibelLevelForDisplay
        {
            get
            {
                if (DecibelLevel == null || DecibelLevel == double.NegativeInfinity)
                {
                    return "N/A";
                }
                return ((int)Math.Round(DecibelLevel ?? double.NegativeInfinity)).ToString();
            }
        }

        /// <summary>
        /// Mezmo status of the node.
        /// </summary>
        public OrcanodeOnlineStatus MezmoStatus
        {
            get
            {
                if (!this.MezmoLogSize.HasValue)
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (this.MezmoLogSize.Value == 0)
                {
                    // No recent log entries, so the logger must be offline.
                    return OrcanodeOnlineStatus.Offline;
                }
                if (this.MezmoViewId.IsNullOrEmpty())
                {
                    return OrcanodeOnlineStatus.NoView;
                }
                return OrcanodeOnlineStatus.Online;
            }
        }

        public string DisplayName
        {
            get
            {
                if (!this.OrcasoundName.IsNullOrEmpty())
                {
                    return this.OrcasoundName;
                }
                return Orcanode.DataplicityNameToDisplayName(this.DataplicityName);
            }
        }

        /// <summary>
        /// Extracts the location portion from the DisplayName by removing the prefix before " at ".
        /// For example, "Hydrophone at Bush Point" becomes "Bush Point".
        /// Used for matching with OrcaHello detection location names.
        /// This is a temporary workaround since ideally it should be the same as the DisplayName.
        /// </summary>
        public string OrcaHelloDisplayName
        {
            get
            {
                string displayName = this.DisplayName;
                int index = displayName.IndexOf(" at ");
                if (index >= 0)
                {
                    return displayName.Substring(index + 4);
                }
                return displayName;
            }
        }

        /// <summary>
        /// If the manifest file is older than this, the node will be considered offline.
        /// </summary>
        private static TimeSpan MaxUploadDelay
        {
            get
            {
                string? maxUploadDelayMinutesString = Fetcher.Configuration?["ORCASOUND_MAX_UPLOAD_DELAY_MINUTES"];
                int maxUploadDelayMinutes = int.TryParse(maxUploadDelayMinutesString, out var minutes) ? minutes : _defaultMaxUploadDelayMinutes;
                return TimeSpan.FromMinutes(maxUploadDelayMinutes);
            }
        }

        /// <summary>
        /// Gets the maximum lag considered healthy for an orcanode.
        /// </summary>
        /// <remarks>The value is read from the ORCASOUND_MAX_HEALTHY_LAG_MINUTES configuration setting.
        /// If the setting is missing or invalid, it defaults to 5 minutes.</remarks>
        private static TimeSpan MaxHealthyLagMinutes
        {
            get
            {
                string? maxHealthyLagMinutesString = Fetcher.Configuration?["ORCASOUND_MAX_HEALTHY_LAG_MINUTES"];
                int maxHealthyLagMinutes = (int.TryParse(maxHealthyLagMinutesString, out var minutes) && (minutes > 0)) ? minutes : 5;
                return TimeSpan.FromMinutes(maxHealthyLagMinutes);
            }
        }

        /// <summary>
        /// Formats a time span as a concise human-readable duration.
        /// </summary>
        /// <remarks>Durations of at least one day are represented as whole days.</remarks>
        /// <param name="ts">The time span to format.</param>
        /// <returns>A duration string using days, hours, minutes, and seconds; durations of less than one second return "0s".</returns>
        public static string FormatTimeSpan(TimeSpan ts)
        {
            string result = string.Empty;

            // If >1 day old, just say days.
            if (ts.Days > 0) return $"{ts.Days} days";
            if (ts.Hours > 0) result += $"{ts.Hours}h ";
            if (ts.Minutes > 0) result += $"{ts.Minutes}m ";
            if (ts.Seconds > 0) result += $"{ts.Seconds}s";

            return string.IsNullOrWhiteSpace(result) ? "0s" : result.Trim();
        }

        /// <summary>
        /// Value in the latest.txt file, as a Local DateTime.
        /// </summary>
        public DateTime? LatestRecordedLocal => Fetcher.UtcToLocalDateTime(LatestRecordedUtc);

        /// <summary>
        /// Last modified timestamp on the latest.txt file, in local time.
        /// </summary>
        public DateTime? LatestUploadedLocal => Fetcher.UtcToLocalDateTime(LatestUploadedUtc);

        /// <summary>
        /// Last modified timestamp on the manifest file, in local time.
        /// </summary>
        public DateTime? ManifestUpdatedLocal => Fetcher.UtcToLocalDateTime(ManifestUpdatedUtc);

        /// <summary>
        /// Last time the S3 instance was queried, in local time.
        /// </summary>
        public DateTime? LastCheckedLocal => Fetcher.UtcToLocalDateTime(LastCheckedUtc);

        /// <summary>
        /// The disk usage percentage.
        /// </summary>
        public long DiskUsagePercentage => (DiskCapacity > 0) ? (100 * DiskUsed / DiskCapacity) : 0;

        /// <summary>
        /// Gets the disk usage rounded to gigabytes.
        /// </summary>
        public long DiskUsedInGigs => (long)Math.Round(DiskUsed / 1000000000.0);

        /// <summary>
        /// Gets the disk capacity in gigabytes.
        /// </summary>
        public long DiskCapacityInGigs => (long)Math.Round(DiskCapacity / 1000000_000.0);

        /// <summary>
        /// Gets the current Dataplicity connection status.
        /// </summary>
        /// <remarks>The status is Absent when no Dataplicity serial is configured, Unknown when the
        /// online status is unavailable, Online when Dataplicity is online, and Offline otherwise.</remarks>
        public OrcanodeOnlineStatus DataplicityConnectionStatus
        {
            get
            {
                if (string.IsNullOrEmpty(DataplicitySerial))
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (!DataplicityOnline.HasValue)
                {
                    return OrcanodeOnlineStatus.Unknown;
                }
                return (DataplicityOnline.Value) ? OrcanodeOnlineStatus.Online : OrcanodeOnlineStatus.Offline;
            }
        }

        /// <summary>
        /// Whether the Raspberry Pi is connected to the SocketXP service.
        /// </summary>
        public OrcanodeOnlineStatus SocketXPConnectionStatus
        {
            get
            {
                if (string.IsNullOrEmpty(SocketXPDeviceStatus))
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (SocketXPDeviceStatus == "Online")
                {
                    return OrcanodeOnlineStatus.Online;
                }
                return OrcanodeOnlineStatus.Offline;
            }
        }

        /// <summary>
        /// Determines whether the process has been running continuously for more than 20 minutes.
        /// </summary>
        /// <param name="runningSince">The UTC timestamp when the process began running.</param>
        /// <returns><see langword="true"/> if <paramref name="runningSince"/> has a value and the elapsed running time exceeds
        /// 20 minutes; otherwise, <see langword="false"/>.</returns>
        private bool IsStable(DateTime? runningSince)
        {
            if (runningSince.HasValue)
            {
                TimeSpan runTime = DateTime.UtcNow - runningSince.Value;
                if (runTime > TimeSpan.FromMinutes(20))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Check whether an OrcaHello container has been stable for a while.
        /// </summary>
        private bool IsOrcaHelloStable => IsStable(OrcaHelloInferencePodRunningSince);

        /// <summary>
        /// Check whether a PODS-AI container has been stable for a while.
        /// </summary>
        private bool IsPodsAIStable => IsStable(PodsAIInferencePodRunningSince);

        /// <summary>
        /// Gets the current online status of the OrcaHello inference.
        /// </summary>
        /// <remarks>The status is determined by the OrcaHello configuration, inference pod readiness,
        /// restart stability, audio lag, and lag availability.</remarks>
        public OrcanodeOnlineStatus OrcaHelloStatus
        {
            get
            {
                if (OrcaHelloId.IsNullOrEmpty())
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (!(OrcaHelloInferencePodReady ?? false))
                {
                    return OrcanodeOnlineStatus.Offline;
                }
                if (((OrcaHelloInferenceRestartCount ?? 0) > 0) && !IsOrcaHelloStable)
                {
                    return OrcanodeOnlineStatus.Unstable;
                }
                if ((OrcaHelloInferencePodLag ?? TimeSpan.Zero) > MaxHealthyLagMinutes)
                {
                    return OrcanodeOnlineStatus.Lagged;
                }
                if (!OrcaHelloInferencePodLag.HasValue)
                {
                    // Can't find audio.
                    return OrcanodeOnlineStatus.Offline;
                }
                return OrcanodeOnlineStatus.Online;
            }
        }

        /// <summary>
        /// Gets the online status of the Pods AI inference pod.
        /// </summary>
        public OrcanodeOnlineStatus PodsAIStatus
        {
            get
            {
                if (PodsAIId.IsNullOrEmpty())
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (!(PodsAIInferencePodReady ?? false))
                {
                    return OrcanodeOnlineStatus.Offline;
                }
                if (((PodsAIInferenceRestartCount ?? 0) > 0) && !IsPodsAIStable)
                {
                    return OrcanodeOnlineStatus.Unstable;
                }
                if ((PodsAIInferencePodLag ?? TimeSpan.Zero) > MaxHealthyLagMinutes)
                {
                    return OrcanodeOnlineStatus.Lagged;
                }
                if (!PodsAIInferencePodLag.HasValue)
                {
                    // Can't find audio.
                    return OrcanodeOnlineStatus.Offline;
                }
                return OrcanodeOnlineStatus.Online;
            }
        }

        /// <summary>
        /// Gets the online status of the Orcasound service.
        /// </summary>
        public OrcanodeOnlineStatus OrcasoundStatus
        {
            get
            {
                if (OrcasoundSlug.IsNullOrEmpty())
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (!(OrcasoundVisible ?? true))
                {
                    return OrcanodeOnlineStatus.Hidden;
                }
                return OrcanodeOnlineStatus.Online;
            }
        }

        /// <summary>
        /// Gets the current status of the S3 audio stream.
        /// </summary>
        /// <remarks>The status is absent when recording or manifest timestamps are unavailable,
        /// unauthorized when the latest recording timestamp is the minimum value, and offline when the manifest is
        /// older than the maximum upload delay. The status also becomes online when absent audio status is associated
        /// with a nonzero audio standard deviation.</remarks>
        public OrcanodeOnlineStatus S3StreamStatus
        {
            get
            {
                if (!LatestRecordedUtc.HasValue)
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                if (LatestRecordedUtc == DateTime.MinValue)
                {
                    return OrcanodeOnlineStatus.Unauthorized;
                }
                if (!ManifestUpdatedUtc.HasValue || !LastCheckedUtc.HasValue)
                {
                    return OrcanodeOnlineStatus.Absent;
                }
                TimeSpan manifestAge = LastCheckedUtc.Value.Subtract(ManifestUpdatedUtc.Value);
                if (manifestAge > MaxUploadDelay)
                {
                    return OrcanodeOnlineStatus.Offline;
                }

                if (AudioStreamStatus == OrcanodeOnlineStatus.Absent && AudioStandardDeviation != 0.0)
                {
                    AudioStreamStatus = OrcanodeOnlineStatus.Online;
                }

                return AudioStreamStatus ?? OrcanodeOnlineStatus.Absent;
            }
        }

        /// <summary>
        /// Gets the deployment type associated with the node.
        /// </summary>
        public string Type
        {
            get
            {
                if (this.S3Bucket.StartsWith("dev"))
                {
                    return "Dev";
                }
                if (this.DataplicityName.StartsWith("live", StringComparison.OrdinalIgnoreCase))
                {
                    return "Live";
                }
                if (this.DataplicityName.StartsWith("dev", StringComparison.OrdinalIgnoreCase))
                {
                    return "Dev";
                }
                if (this.DataplicityName.StartsWith("beta", StringComparison.OrdinalIgnoreCase))
                {
                    return "Beta";
                }
                return "Unknown";
            }
        }

        public static string OnlineString => "up";

        // Convert to a display string.
        public static string GetStatusString(OrcanodeOnlineStatus status) => (status == OrcanodeOnlineStatus.Online) ? OnlineString : status.ToString().ToUpper();

        /// <summary>
        /// Gets the display status of the Orcasound stream.
        /// </summary>
        public string OrcasoundOnlineStatusString
        {
            get
            {
                // Snapshot the status.
                OrcanodeOnlineStatus status = S3StreamStatus;

                // Convert to a display string.
                return GetStatusString(status);
            }
        }

        /// <summary>
        /// Gets whether the container should be restarted during the current polling window.
        /// </summary>
        /// <remarks>The node must be online through Dataplicity and have an offline or silent S3 stream
        /// status. Reboot eligibility is limited to the configured polling interval after the configured hourly
        /// offset.</remarks>
        public bool NeedsRebootForContainerRestart
        {
            get
            {
                if (!(DataplicityOnline ?? false))
                {
                    // Dataplicity must be online.
                    return false;
                }
                if (this.S3StreamStatus != OrcanodeOnlineStatus.Offline &&
                    this.S3StreamStatus != OrcanodeOnlineStatus.Silent)
                {
                    // S3 Stream status must be offline or silent.
                    return false;
                }
                TimeSpan interval = PeriodicTasks.FrequencyToPoll;
                DateTime utcNow = DateTime.UtcNow;

                // Get the configured hour offset for reboot timing.
                string? hourOffsetString = Fetcher.Configuration?["ORCASOUND_REBOOT_HOUR_OFFSET_MINUTES"];
                int hourOffsetMinutes = int.TryParse(hourOffsetString, out var offset) ? offset : 0;

                // Calculate time since the configured offset within the hour.
                DateTime hourWithOffset = utcNow.Date.AddHours(utcNow.Hour).AddMinutes(hourOffsetMinutes);
                TimeSpan sinceOffsetTime = utcNow - hourWithOffset;

                // Handle case where offset pushes us to next hour.
                if (sinceOffsetTime < TimeSpan.Zero)
                {
                    sinceOffsetTime = sinceOffsetTime.Add(TimeSpan.FromHours(1));
                }

                if (sinceOffsetTime >= interval)
                {
                    // Only reboot within the first polling interval after the offset time.
                    // This is so we only try a reboot at most once per hour.
                    return false;
                }
                return true;
            }
        }
        #endregion derived

        #region methods

        public OrcanodeIftttDTO ToIftttDTO() => new OrcanodeIftttDTO(ID, DisplayName);

        private static bool IsStateOnline(string state) => (state == "up" || state == "Online");

        /// <summary>
        /// Calculates the uptime percentage for a node based on its events since a specified date.
        /// Only events matching the specified type are considered when calculating uptime.
        /// The uptime is calculated based on the online/offline state indicated by these events.
        /// </summary>
        /// <param name="orcanodeId">The ID of the node to calculate uptime for</param>
        /// <param name="events">List of node events</param>
        /// <param name="since">The start date for uptime calculation</param>
        /// <param name="type">The specific event type to calculate uptime for (e.g., "hydrophone stream")</param>
        /// <returns>Uptime percentage as an integer between 0 and 100</returns>
        /// <exception cref="ArgumentException">Thrown when orcanodeId is null or empty</exception>
        public static int GetUptimePercentage(string orcanodeId, List<OrcanodeEvent> events, DateTime since, string type)
        {
            if (string.IsNullOrEmpty(orcanodeId))
            {
                throw new ArgumentException("Node ID cannot be null or empty", nameof(orcanodeId));
            }
            if (since > DateTime.UtcNow)
            {
                throw new ArgumentException("Start date cannot be in the future", nameof(since));
            }
            if (events == null)
            {
                return 0;
            }

            TimeSpan up = TimeSpan.Zero;
            TimeSpan down = TimeSpan.Zero;
            DateTime start = since;
            string lastValue = string.Empty;

            // Get events sorted by date to ensure correct chronological processing.
            var nodeEvents = events
                   .Where(e => e.OrcanodeId == orcanodeId && e.Type == type)
                   .OrderBy(e => e.DateTimeUtc)
                   .ToList();

            // Compute uptime percentage by looking at OrcanodeEvents over the past week.
            foreach (OrcanodeEvent e in nodeEvents)
            {
                if (e.DateTimeUtc <= since)
                {
                    // Event is too old.
                    lastValue = e.Value;
                    continue;
                }
                DateTime current = e.DateTimeUtc;

                // When collecting "all" events, we only want to count time
                // starting with the first event for the node, not across all
                // time or we'd end up with about 0% uptime.
                // For other time ranges, use the full week or month.
                if (start > DateTime.MinValue)
                {
                    if (IsStateOnline(lastValue))
                    {
                        up += (current - start);
                    }
                    else if (lastValue == "UNINTELLIGIBLE")
                    {
                        if (IsStateOnline(e.Value))
                        {
                            // The hum went away so treat it as up the whole time.
                            up += (current - start);
                        }
                        else
                        {
                            // The situation got worse so treat it as down since going unintelligible.
                            down += (current - start);
                        }
                    }
                    else
                    {
                        down += (current - start);
                    }
                }
                start = current;
                lastValue = e.Value;
            }

            // Account for the reminder of the time until now.
            DateTime now = DateTime.UtcNow;
            if (IsStateOnline(lastValue))
            {
                up += now - start;
            }
            else
            {
                // Treat unintelligible as down.
                down += now - start;
            }

            TimeSpan totalTime = up + down;
            if (totalTime == TimeSpan.Zero)
            {
                return 0;
            }
            int percentage = (int)((100.0 * up) / totalTime + 0.5);
            return percentage;
        }

        /// <summary>
        /// Derive a human-readable display name from a Dataplicity node name.
        /// </summary>
        /// <param name="dataplicityName">The node name at Dataplicity</param>
        /// <returns>Display name string</returns>
        public static string DataplicityNameToDisplayName(string dataplicityName)
        {
            string displayName = dataplicityName;
            int index = dataplicityName.IndexOf(": ");
            if (index >= 0)
            {
                displayName = dataplicityName.Substring(index + 2);
            }
            index = dataplicityName.IndexOf("Rpi ");
            if (index >= 0)
            {
                displayName = dataplicityName.Substring(index + 4);
            }
            return displayName;
        }

        /// <summary>
        /// Derive a default S3 node name from a Dataplicity node name.
        /// </summary>
        /// <param name="dataplicityName">The node name at Dataplicity</param>
        /// <returns>Default S3 node name</returns>
        public static string DataplicityNameToS3Name(string dataplicityName)
        {
            string s3Name = dataplicityName;
            int index = dataplicityName.IndexOf(": ");
            if (index >= 0)
            {
                s3Name = dataplicityName.Substring(index + 2);
            }
            s3Name = s3Name.ToLower().Replace(' ', '_');
            if (!s3Name.StartsWith("rpi_"))
            {
                s3Name = "rpi_" + s3Name;
            }
            return s3Name;
        }

        /// <summary>
        /// Gets a display string representing the OrcaHello status.
        /// </summary>
        /// <remarks>Returns the formatted inference pod lag when the node status is lagged or online and
        /// lag information is available; otherwise, returns the status name.</remarks>
        public string OrcaHelloStatusString
        {
            get
            {
                var status = OrcaHelloStatus;
                if ((status == OrcanodeOnlineStatus.Lagged || status == OrcanodeOnlineStatus.Online) &&
                    (OrcaHelloInferencePodLag.HasValue))
                {
                    return $"{Orcanode.FormatTimeSpan(OrcaHelloInferencePodLag.Value)}";
                }
                return status.ToString();
            }
        }

        /// <summary>
        /// Gets a human-readable status for the Pods AI inference pod.
        /// </summary>
        public string PodsAIStatusString
        {
            get
            {
                var status = PodsAIStatus;
                if ((status == OrcanodeOnlineStatus.Lagged || status == OrcanodeOnlineStatus.Online) &&
                    (PodsAIInferencePodLag.HasValue))
                {
                    return $"{Orcanode.FormatTimeSpan(PodsAIInferencePodLag.Value)}";
                }
                return status.ToString();
            }
        }

        public override string ToString() => DisplayName;

        #endregion methods
    }
}
