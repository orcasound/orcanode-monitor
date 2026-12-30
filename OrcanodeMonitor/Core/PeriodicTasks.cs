// Copyright (c) Orcanode Monitor contributors
// SPDX-License-Identifier: MIT
using OrcanodeMonitor.Data;

namespace OrcanodeMonitor.Core
{
    public class PeriodicTasks : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly InferenceSystemFetcher _inferenceSystemFetcher;
        const int _defaultFrequencyToPollInMinutes = 5;

        /// <summary>
        /// Gets the interval between polling operations.
        /// </summary>
        /// <remarks>The <c>ORCASOUND_POLL_FREQUENCY_IN_MINUTES</c> configuration setting specifies the
        /// polling frequency in minutes. When the setting is missing or invalid, the default polling frequency is
        /// used.</remarks>
        public static TimeSpan FrequencyToPoll
        {
            get
            {
                string? frequencyToPollInMinutesString = Fetcher.GetConfig("ORCASOUND_POLL_FREQUENCY_IN_MINUTES");
                int frequencyToPollInMinutes = (int.TryParse(frequencyToPollInMinutesString, out var minutes)) ? minutes : _defaultFrequencyToPollInMinutes;
                return TimeSpan.FromMinutes(frequencyToPollInMinutes);
            }
        }

        /// <summary>
        /// Gets the number of polls performed per day.
        /// </summary>
        public static double PollsPerDay
        {
            get
            {
                TimeSpan timeSpan = FrequencyToPoll;
                TimeSpan oneDay = TimeSpan.FromDays(1);
                return oneDay.TotalMinutes / timeSpan.TotalMinutes;
            }
        }

        private readonly ILogger<PeriodicTasks> _logger;

        public PeriodicTasks(IServiceScopeFactory scopeFactory, ILogger<PeriodicTasks> logger, InferenceSystemFetcher inferenceSystemFetcher)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
            _inferenceSystemFetcher = inferenceSystemFetcher;
        }

        /// <summary>
        /// Executes the background task repeatedly until cancellation is requested.
        /// </summary>
        /// <remarks>The task executes immediately, waits for the configured polling interval between
        /// executions, and logs execution failures.</remarks>
        /// <param name="stoppingToken">The token that signals the background task to stop.</param>
        /// <returns>A task that represents the asynchronous execution of the background task.</returns>
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // Execute business logic.
                    await ExecuteTask();

                    // Schedule the next execution.
                    await Task.Delay(FrequencyToPoll, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error executing background task.");
                }
            }
        }

        /// <summary>
        /// Executes a background monitoring cycle that refreshes orcanode status and performs related maintenance
        /// checks.
        /// </summary>
        /// <remarks>Orcasound data is refreshed first because it is authoritative for the orcanode
        /// list.</remarks>
        /// <returns>A task that completes when all monitoring updates and reboot checks finish.</returns>
        private new async Task ExecuteTask()
        {
            _logger.LogInformation("Background task executed.");

            using var scope = _scopeFactory.CreateScope();
            OrcanodeMonitorContext context = scope.ServiceProvider.GetRequiredService<OrcanodeMonitorContext>();

            // Fetch orcasound data first since it's authoritative for the Orcanode list.
            await Fetcher.UpdateOrcasoundDataAsync(context, _logger);

            await DataplicityFetcher.UpdateDataplicityDataAsync(context, _logger);

            await SocketXPFetcher.UpdateSocketXPDataAsync(context, _logger);

            await MezmoFetcher.UpdateMezmoDataAsync(context, _logger);

            await Fetcher.UpdateS3DataAsync(context, _logger);

            // Update both OrcaHello and PODS-AI using a shared pod snapshot to reduce K8s API load.
            await _inferenceSystemFetcher.UpdateBothInferenceSystemsAsync(context, _logger);

            await DataplicityFetcher.CheckForRebootsNeededAsync(context, _logger);
        }
    }
}
