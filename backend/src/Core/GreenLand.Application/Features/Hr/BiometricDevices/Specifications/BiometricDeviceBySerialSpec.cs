using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.BiometricDevices.Specifications;

public sealed class BiometricDeviceBySerialSpec : BaseSpecification<BiometricDevice>
{
    public BiometricDeviceBySerialSpec(string deviceSerial) : base(d => d.DeviceSerial == deviceSerial)
    {
    }
}
