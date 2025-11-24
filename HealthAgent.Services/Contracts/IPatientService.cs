using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace HealthAgent.Services.Contracts
{
    public interface IPatientService
    {
        public Task<string> GetPatientNarrative(
            System.Net.Http.Headers.AuthenticationHeaderValue authHeader,
            string format,
            string? since,
            bool useCache);

        public Task<string> GetClinicalData(string format, string? since, bool useCache);
    }
}
