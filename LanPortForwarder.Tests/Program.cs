using System;
using System.Threading.Tasks;

namespace LanPortForwarder.Tests
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                RunAllAsync().GetAwaiter().GetResult();
                Console.WriteLine("所有验证通过。");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("验证失败：" + ex);
                return 1;
            }
        }

        private static async Task RunAllAsync()
        {
            var validatorTests = new RuleValidatorTests();
            validatorTests.Validate_RejectsDuplicatePortForSameProtocol();
            validatorTests.Validate_AllowsTcpAndUdpOnSamePort();
            validatorTests.Validate_RejectsPortsOutsideValidRange();

            var repositoryTests = new JsonRuleRepositoryTests();
            repositoryTests.SaveAndLoad_PreservesChineseRuleAndReplacesExistingFile();

            var forwardingTests = new ForwardingServiceTests();
            await forwardingTests.TcpService_ForwardsDataInBothDirections();
            await forwardingTests.UdpService_ForwardsRequestAndResponse();
        }
    }
}
