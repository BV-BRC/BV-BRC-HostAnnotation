using HostAnnotation.Common;
using HostAnnotation.DataProviders;
using HostAnnotation.Models;
using HostAnnotation.Utilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
//using System.Text;
//using static HostAnnotation.Common.Names;

namespace HostAnnotation.Services {

    public class AnnotationService : IAnnotationService {

        // The configuration properties.
        //private readonly IConfiguration _configuration;

        // The database options.
        private readonly DatabaseOptions _dbOptions;

        // The data provider for annotation data.
        protected AnnotationDataProvider _dataProvider;

        private readonly ILogger<AnnotationService> _logger;

        // A service for curated words.
        protected ICuratedWordService _wordService;


        // C-tor
        public AnnotationService(IOptions<DatabaseOptions> dbOptions, ILogger<AnnotationService> logger_, ICuratedWordService wordService_) {

            _dbOptions = dbOptions?.Value ?? throw new ArgumentNullException(nameof(dbOptions));

            // Get and validate the database connection string.
            string? dbConnectionString = _dbOptions.ConnectionString;
            if (string.IsNullOrEmpty(dbConnectionString)) { throw new Exception("Invalid database connection string"); }

            // Initialize the data provider
            _dataProvider = new AnnotationDataProvider(dbConnectionString);

            // Update the log using this object.
            _logger = logger_;

            // A service for curated words.
            _wordService = wordService_;
        }


        public async Task<Result> annotateHost(CuratedWords curatedWords_, HostQuery host_) {
            
            string? filteredText = null;
            bool isValid = false;

            try {
                // Remove the filtered characters from the host text.
                filteredText = curatedWords_.removeFilteredCharacters(host_.text);
                if (string.IsNullOrEmpty(filteredText)) {
                    var message = $"Error with '{host_.text}' (id: {host_.id}): Invalid text after removing filtered characters";
                    _logger.LogError(message);
                    _dataProvider.updateHostStatus(filteredText, host_.id, isValid, "Invalid text after removing filtered characters");
                    return Result.failure(message);
                }

                // Replace any subspecies qualifiers with a comma delimiter.
                filteredText = curatedWords_.replaceSubspeciesQualifiers(filteredText);
                if (string.IsNullOrEmpty(filteredText)) {
                    var message = $"Error with '{host_.text}' (id: {host_.id}): Invalid text after replacing subspecies qualifiers";
                    _logger.LogError(message);
                    _dataProvider.updateHostStatus(filteredText, host_.id, isValid, "Invalid text after replacing subspecies qualifiers");
                    return Result.failure(message);
                }

                // Remove age/date text from the hostname.
                filteredText = Constants.AgeTextRegEx().Replace(filteredText, " ").Trim();
                if (string.IsNullOrEmpty(filteredText)) {
                    var message = $"Error with '{host_.text}' (id: {host_.id}): Invalid text after removing age/date text";
                    _logger.LogError(message);
                    _dataProvider.updateHostStatus(filteredText, host_.id, isValid, "Invalid text after removing age/date text");
                    return Result.failure(message);
                }

                // Consolidate whitespace
                filteredText = filteredText.Replace("  ", " ");

                // Remove leading and trailing commas.
                if (filteredText.StartsWith(",")) { filteredText = filteredText.Substring(1); }
                if (filteredText.EndsWith(",")) { filteredText = filteredText.Substring(0, filteredText.Length - 1); }

                // Split the filtered host text on commas.
                string[] tokens = filteredText.Split(Constants.DELIMITER_COMMA, StringSplitOptions.RemoveEmptyEntries);

                // If no valid tokens were found, flag the host as invalid and return it.
                if (tokens == null || tokens.Length < 1) {
                    var message = $"Error with '{host_.text}' (id: {host_.id}): Invalid text, no host tokens were found";
                    _logger.LogError(message);
                    _dataProvider.updateHostStatus(filteredText, host_.id, isValid, "Invalid text: no host tokens were found");
                    return Result.failure(message);
                }

                bool isOneOfMany = tokens.Length > 0;

                foreach (string token in tokens) {

                    if (token == null) { continue; }

                    string trimmedToken = token.Trim();
                    if (trimmedToken.Length < 1) { continue; }

                    // Create host token variations on the unmodified text.
                    await _dataProvider.createHostTokenVariations(trimmedToken, Terms.host_token_type.unmodified, host_.id, isOneOfMany);

                    //--------------------------------------------------------------------------------------------------------
                    // Stop words
                    //--------------------------------------------------------------------------------------------------------
                    bool foundStopWord = false;

                    string? stopWordsRemoved = curatedWords_.removeStopWords(trimmedToken, ref foundStopWord);

                    // If we found one or more stop words, create host token variations on the result text.
                    if (foundStopWord && !string.IsNullOrEmpty(stopWordsRemoved)) {
                        await _dataProvider.createHostTokenVariations(stopWordsRemoved, Terms.host_token_type.stop_words_removed, host_.id, isOneOfMany);
                    }

                    //--------------------------------------------------------------------------------------------------------
                    // Alt spellings or synonyms
                    //--------------------------------------------------------------------------------------------------------
                    bool foundAltOrSynonym = false;

                    string? altOrSynonym = curatedWords_.replaceAltSpellingsAndSynonyms(trimmedToken, ref foundAltOrSynonym);

                    // If no alt spellings or synonyms were found in the trimmed token but we found stop words, look for 
                    // alt spellings or synonyms in the token without stop words.
                    if (!foundAltOrSynonym && foundStopWord && !string.IsNullOrEmpty(stopWordsRemoved)) {
                        altOrSynonym = curatedWords_.replaceAltSpellingsAndSynonyms(stopWordsRemoved, ref foundAltOrSynonym);
                        if (foundAltOrSynonym && !string.IsNullOrEmpty(altOrSynonym)) {
                            await _dataProvider.createHostTokenVariations(altOrSynonym, Terms.host_token_type.alt_spelling_or_synonym, host_.id, isOneOfMany);
                        }
                    }
                }

                // Search taxonomy databases for all of the host tokens we just created.
                await _dataProvider.createHostnameTaxonMatches(host_.id);

                // Create host token annotations
                await _dataProvider.createHostTokenAnnotations(null, host_.id);

                // Create the annotated host.
                await _dataProvider.createAnnotatedHost(host_.id);

                isValid = true;

                // The host has been successfully processed.
                // TODO: We should only update the host status to "valid" if a valid annotation was generated. If necesssary, this
                // can be handled as a post process.
                _dataProvider.updateHostStatus(filteredText, host_.id, isValid);

            } catch (Exception exc_) {
                return Result.failure(exc_.Message);
            }

            return Result.success();
        }


        // Annotate all hosts with this group ID. If a non-null max hosts value is provided, only that many hosts will
        // be processed now. Otherwise, all valid hosts in the specified group (possibly only unprocessed)
        // will be annotated.
        public async Task<int> annotateHostGroup(int groupID_, int? maxHosts_) {

            // This will be incremented when a host is successfully annotated.
            int hostCount = 1;

            // Load curated words
            CuratedWords? curatedWords = await _wordService.getCuratedWords();
            if (curatedWords == null) { throw new Exception("Invalid curated words"); }

            List<HostQuery>? hosts = await _dataProvider.getHostsByGroup(groupID_, maxHosts_);
            if (hosts == null || hosts.Count < 1) {
                _logger.LogError($"All hosts with group ID {groupID_} have been processed");
                throw SmartException.create($"All hosts with group ID {groupID_} have been processed");
            }

            foreach (var host in hosts) {

                var result = await annotateHost(curatedWords, host);
                if (result.isFailure) {
                    var message = result.getErrorMessage("An unknown error occurred");
                    _logger.LogInformation($"[{hostCount}] Unable to annotate '{host.text}' (host ID {host.id}): {message}");
                } else {
                    _logger.LogInformation($"[{hostCount}] Successfully annotated '{host.text}' (host ID {host.id})");
                }

                hostCount++;
            }

            return hostCount;
        }


        /*
        public async Task<AnnotatedHost?> annotateHostText(bool forceReannotation_, string initialText_, CuratedWords? curatedWords_ = null) {

            AnnotatedHost? annotatedHost = null;

            // Load curated words
            if (curatedWords_ == null) {
                curatedWords_ = await _wordService.getCuratedWords();
                if (curatedWords_ == null) { 
                    throw new Exception("Invalid curated words"); 
                }
            }
            
            // Remove the filtered characters from the initial text and populate the filtered text.
            string? filteredText = curatedWords_.removeFilteredCharacters(initialText_);
            if (string.IsNullOrEmpty(filteredText)) { 
                throw SmartException.create("Invalid text after removing filtered characters"); 
            }

            // Is the host already in the database? If not, it will be added.
            bool isNew = true;

            // Is there already a host with this filtered text? If not, create the host. Either way, return the host ID.
            int hostID = _dataProvider.lookupHostID(filteredText, initialText_, ref isNew);

            if (!isNew) {
                if (!forceReannotation_) {
                    // Return the existing (?) annotated host.
                    return await _dataProvider.getAnnotatedHost(hostID);
                } else {
                    // TODO: clear existing host tokens, annotation, etc.
                }
            }

            var hostQuery = new HostQuery(filteredText, hostID, initialText_);

            var result = await annotateHost(curatedWords_, hostQuery);


        }*/


        public async Task<int> annotateHosts(List<int> hostIDs_) {

            // This will be incremented when a host is successfully annotated.
            int hostCount = 1;

            // Load curated words
            CuratedWords? curatedWords = await _wordService.getCuratedWords();
            if (curatedWords == null) { throw new Exception("Invalid curated words"); }

            List<HostQuery>? hosts = await _dataProvider.getHostsByID(hostIDs_);
            if (hosts == null || hosts.Count < 1) {
                _logger.LogError($"No hosts were found for the IDs provided");
                throw SmartException.create($"No hosts were found for the IDs provided");
            }

            foreach (var host in hosts) {

                var result = await annotateHost(curatedWords, host);
                if (result.isFailure) {
                    var message = result.getErrorMessage("An unknown error occurred");
                    _logger.LogInformation($"[{hostCount}] Unable to annotate '{host.text}' (host ID {host.id}): {message}");
                } else {
                    _logger.LogInformation($"[{hostCount}] Successfully annotated '{host.text}' (host ID {host.id})");
                }

                hostCount++;
            }

            return hostCount;
        }


        public async Task<AnnotatedHost?> annotateHostText(string initialText_) {

            AnnotatedHost? annotatedHost = null;

            // Load curated words
            CuratedWords? curatedWords = await _wordService.getCuratedWords();
            if (curatedWords == null) { throw new Exception("Invalid curated words"); }

            // Remove the filtered characters from the initial text and populate the filtered text.
            string? filteredText = curatedWords.removeFilteredCharacters(initialText_);
            if (string.IsNullOrEmpty(filteredText)) { throw SmartException.create("Invalid text after removing filtered characters"); }

            // Is the host already in the database? If not, it will be added.
            bool isNew = true;

            // Is there already a host with this filtered text? If not, create the host. Either way, return the host ID.
            int hostID = _dataProvider.lookupHostID(filteredText, initialText_, ref isNew);

            if (!isNew) {
                // Return the annotated host.
                //return _dataProvider.getAnnotatedHost(hostID);
            }

            // Replace any subspecies qualifiers with a comma delimiter.
            filteredText = curatedWords.replaceSubspeciesQualifiers(filteredText);
            if (string.IsNullOrEmpty(filteredText)) { throw SmartException.create("Invalid text after replacing subspecies qualifiers"); }

            // Remove age/date text from the hostname.
            filteredText = Constants.AgeTextRegEx().Replace(filteredText, "").Trim();
            if (string.IsNullOrEmpty(filteredText)) { throw SmartException.create("Invalid text after removing age/date text"); }

            // Split the filtered host text on commas.
            string[] tokens = filteredText.Split(Constants.DELIMITER_COMMA, StringSplitOptions.RemoveEmptyEntries);

            // If no valid tokens were found, flag the host as invalid and return it.
            if (tokens == null || tokens.Length < 1) { throw SmartException.create("Invalid text: no host tokens were found"); }

            bool isOneOfMany = tokens.Length > 0;

            foreach (string token in tokens) {

                if (token == null) { continue; }

                string trimmedToken = token.Trim();
                if (trimmedToken.Length < 1) { continue; }

                // Create host token variations on the unmodified text.
                await _dataProvider.createHostTokenVariations(trimmedToken, Terms.host_token_type.unmodified, hostID, isOneOfMany);

                //--------------------------------------------------------------------------------------------------------
                // Stop words
                //--------------------------------------------------------------------------------------------------------
                bool foundStopWord = false;

                string? stopWordsRemoved = curatedWords.removeStopWords(trimmedToken, ref foundStopWord);

                // If we found one or more stop words, create host token variations on the result text.
                if (foundStopWord && !string.IsNullOrEmpty(stopWordsRemoved)) {
                    await _dataProvider.createHostTokenVariations(stopWordsRemoved, Terms.host_token_type.stop_words_removed, hostID, isOneOfMany);
                }

                //--------------------------------------------------------------------------------------------------------
                // Alt spellings or synonyms
                //--------------------------------------------------------------------------------------------------------
                bool foundAltOrSynonym = false;

                string? altOrSynonym = curatedWords.replaceAltSpellingsAndSynonyms(trimmedToken, ref foundAltOrSynonym);
                //if (string.IsNullOrEmpty(altOrSynonym)) { continue; }

                // If no alt spellings or synonyms were found in the trimmed token but stop words were found, look for 
                // alt spellings or synonyms in the token without stop words.
                if (!foundAltOrSynonym && foundStopWord && !string.IsNullOrEmpty(stopWordsRemoved)) {
                    altOrSynonym = curatedWords.replaceAltSpellingsAndSynonyms(stopWordsRemoved, ref foundAltOrSynonym);
                    if (foundAltOrSynonym && !string.IsNullOrEmpty(altOrSynonym)) {
                        await _dataProvider.createHostTokenVariations(altOrSynonym, Terms.host_token_type.alt_spelling_or_synonym, hostID, isOneOfMany);
                    }
                }
            }

            // Search taxonomy databases for all of the host tokens we just created.
            await _dataProvider.createHostnameTaxonMatches(hostID);

            // Create host token annotations
            await _dataProvider.createHostTokenAnnotations(null, hostID);

            // Create the annotated host.
            await _dataProvider.createAnnotatedHost(hostID);

            // Get the annotated host.
            annotatedHost = await _dataProvider.getAnnotatedHost(hostID);

            return annotatedHost;
        }
        
        public async Task<AnnotatedHost?> getAnnotatedHost(int hostID) {
            return await _dataProvider.getAnnotatedHost(hostID);
        }

        public async Task<List<HostTaxonMatch>?> getHostTaxaMatches(int hostID_) {
            return await _dataProvider.getHostTaxaMatches(hostID_);
        }

        public async Task<Result<string?>> normalizeAnnotatedCommonNames(int? groupID_) {
            return await _dataProvider.normalizeAnnotatedCommonNames(groupID_);
        }

        public async Task<Result<string?>> normalizeIdpccCommonNames() {
            return await _dataProvider.normalizeIdpccCommonNames();
        }

        // TEMP
        public async Task<Result<string?>> normalizeAnnotatedSynonyms() {
            return await _dataProvider.normalizeAnnotatedSynonyms();
        }

        public async Task<Result<string>> postProcessAnnotations(List<int> groupIDs_) {

            // Mark invalid host names as invalid.
            return await this._dataProvider.invalidateHostnames(groupIDs_);
        }

        public async Task<Result<List<AnnotatedHost>?>> searchAnnotatedHosts(string searchText_) {
            return await _dataProvider.searchAnnotatedHosts(searchText_);
        }

        // other members unchanged...
    }
}