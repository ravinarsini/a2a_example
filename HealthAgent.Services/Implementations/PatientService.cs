using System.Net.Http.Headers;

namespace HealthAgent.Services.Contracts
{
    public class PatientService : IPatientService
    {
        public async Task<string> GetPatientNarrative(
            AuthenticationHeaderValue authHeader,
            string format,
            string? since,
            bool useCache)
        {
            return await Task.FromResult("Patient narrative data");
        }

        public async Task<string> GetClinicalData(string format, string? since, bool useCache)
        {
            return await Task.FromResult("Clinical data");
        }
    }
}
