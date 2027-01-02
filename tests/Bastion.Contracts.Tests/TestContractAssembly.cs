using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.ServiceModel;
using System.Xml;
using Bastion.Contracts.Accounts;
using Bastion.Contracts.Accounts.Login;
using Bastion.Contracts.Accounts.TwoFactor;
using Bastion.Contracts.Notifications;
using Bastion.Contracts.Sessions;
using Xunit;

namespace Bastion.Contracts.Tests;

public sealed class TestContractAssembly
{
    private const BindingFlags DeclaredProperties = BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
    private const BindingFlags EnumValues = BindingFlags.Public | BindingFlags.Static;

    private static readonly IReadOnlyList<Type> _dataContracts = ListDataContracts();

    public static TheoryData<Type, string, Type[]> DocumentedOperations => new()
    {
        {
            typeof(IAccountService),
            nameof(IAccountService.LogIn),
            [
                typeof(InvalidCredentialsFault),
                typeof(AccountRestrictedFault),
                typeof(TwoFactorRequiredFault),
                typeof(OutdatedClientFault),
            ]
        },
        {
            typeof(IAccountService),
            nameof(IAccountService.EnterAsGuest),
            [typeof(InvalidCredentialsFault), typeof(GuestEntryRejectedFault), typeof(OutdatedClientFault)]
        },
        {
            typeof(IAccountService),
            nameof(IAccountService.SendLoginEmailCode),
            [typeof(InvalidVerificationFault), typeof(AccountRestrictedFault), typeof(EmailCodeNotSentFault)]
        },
        {
            typeof(IAccountService),
            nameof(IAccountService.CompleteLogInWithEmailCode),
            [typeof(InvalidVerificationFault), typeof(LoginCodeRejectedFault), typeof(AccountRestrictedFault)]
        },
        {
            typeof(ITwoFactorService),
            nameof(ITwoFactorService.SendRemovalEmailCode),
            [
                typeof(InvalidSessionFault),
                typeof(InvalidVerificationFault),
                typeof(TwoFactorRejectedFault),
                typeof(AccountRestrictedFault),
                typeof(EmailCodeNotSentFault),
            ]
        },
        {
            typeof(ITwoFactorService),
            nameof(ITwoFactorService.CompleteDisablingWithEmailCode),
            [
                typeof(InvalidSessionFault),
                typeof(InvalidVerificationFault),
                typeof(TwoFactorRejectedFault),
                typeof(AccountRestrictedFault),
            ]
        },
    };

    [Fact]
    public void PublicProperties_AnyDataContractClass_AreDataMembers()
    {
        IEnumerable<PropertyInfo> properties = _dataContracts
            .Where(type => type.IsClass)
            .SelectMany(type => type.GetProperties(DeclaredProperties));

        IReadOnlyList<string> unmarkedProperties = ListUnmarkedMembers(properties, typeof(DataMemberAttribute));

        Assert.Empty(unmarkedProperties);
    }

    [Fact]
    public void Values_AnyDataContractEnum_AreEnumMembers()
    {
        IEnumerable<FieldInfo> values = _dataContracts
            .Where(type => type.IsEnum)
            .SelectMany(type => type.GetFields(EnumValues));

        IReadOnlyList<string> unmarkedValues = ListUnmarkedMembers(values, typeof(EnumMemberAttribute));

        Assert.Empty(unmarkedValues);
    }

    [Fact]
    public void Serializer_AnyConcreteDataContractClass_KeepsItsDefaultInstance()
    {
        IEnumerable<Type> concreteClasses = _dataContracts
            .Where(type => type.IsClass)
            .Where(type => !type.IsAbstract);

        IEnumerable<Type> changedClasses = concreteClasses.Where(IsChangedByRoundTrip);
        IReadOnlyList<Type> brokenClasses = [.. changedClasses];

        Assert.Empty(brokenClasses);
    }

    [Fact]
    public void KnownTypes_AnyNotificationSubclass_IsListed()
    {
        IEnumerable<Type> notificationSubclasses = _dataContracts.Where(type => type.IsSubclassOf(typeof(Notification)));
        IEnumerable<Type> listedTypes = typeof(Notification)
            .GetCustomAttributes<KnownTypeAttribute>(false)
            .Select(knownType => knownType.Type)
            .OfType<Type>();

        IEnumerable<Type> unlistedSubclasses = notificationSubclasses.Except(listedTypes);
        IReadOnlyList<Type> missingKnownTypes = [.. unlistedSubclasses];

        Assert.Empty(missingKnownTypes);
    }

    [Theory]
    [MemberData(nameof(DocumentedOperations))]
    public void FaultContracts_DocumentedOperation_MatchTheDocumentedFaults(
        Type serviceContract,
        string operationName,
        Type[] documentedFaults)
    {
        IReadOnlyList<string> expectedFaults = ListFaultNames(documentedFaults);

        IReadOnlyList<string> declaredFaults = ListDeclaredFaultNames(serviceContract, operationName);

        Assert.Equal(expectedFaults, declaredFaults);
    }

    private static IReadOnlyList<Type> ListDataContracts()
    {
        IEnumerable<Type> markedTypes = typeof(Notification).Assembly
            .GetTypes()
            .Where(type => type.IsDefined(typeof(DataContractAttribute), false));
        IReadOnlyList<Type> dataContracts = [.. markedTypes];
        return dataContracts;
    }

    private static IReadOnlyList<string> ListUnmarkedMembers(IEnumerable<MemberInfo> members, Type requiredAttribute)
    {
        IEnumerable<string> unmarkedMemberNames = members
            .Where(member => !member.IsDefined(requiredAttribute, false))
            .Select(member => $"{member.DeclaringType?.Name}.{member.Name}");
        IReadOnlyList<string> unmarkedMembers = [.. unmarkedMemberNames];
        return unmarkedMembers;
    }

    private static IReadOnlyList<string> ListDeclaredFaultNames(Type serviceContract, string operationName)
    {
        MethodInfo? operation = serviceContract.GetMethod(operationName);
        IEnumerable<Type> declaredFaults = operation?
            .GetCustomAttributes<FaultContractAttribute>(false)
            .Select(faultContract => faultContract.DetailType) ?? [];
        return ListFaultNames(declaredFaults);
    }

    private static IReadOnlyList<string> ListFaultNames(IEnumerable<Type> faultTypes)
    {
        IEnumerable<string> sortedNames = faultTypes
            .Select(faultType => faultType.Name)
            .Order(StringComparer.Ordinal);
        IReadOnlyList<string> faultNames = [.. sortedNames];
        return faultNames;
    }

    private static bool IsChangedByRoundTrip(Type dataContractClass)
    {
        var serializer = new DataContractSerializer(dataContractClass);
        object? defaultInstance = Activator.CreateInstance(dataContractClass);
        string sentXml = Serialize(serializer, defaultInstance);
        string receivedXml = Reserialize(serializer, sentXml);
        return sentXml != receivedXml;
    }

    private static string Serialize(DataContractSerializer serializer, object? instance)
    {
        using var text = new StringWriter();
        using var writer = XmlWriter.Create(text);
        serializer.WriteObject(writer, instance);
        writer.Flush();
        string xml = text.ToString();
        return xml;
    }

    private static string Reserialize(DataContractSerializer serializer, string sentXml)
    {
        using var text = new StringReader(sentXml);
        using var reader = XmlReader.Create(text);
        object? receivedInstance = serializer.ReadObject(reader);
        string receivedXml = Serialize(serializer, receivedInstance);
        return receivedXml;
    }
}
