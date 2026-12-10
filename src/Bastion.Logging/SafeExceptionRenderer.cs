using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using log4net.ObjectRenderer;

namespace Bastion.Logging;

public sealed class SafeExceptionRenderer : IObjectRenderer
{
    private const string Indentation = "    ";
    private const string PartSeparator = "; ";
    private const string StepSeparator = " > ";
    private const string ClassSeparator = "/";
    private const string UnknownFailure = "Failure=Unknown";
    private const string ExceptionSuffix = "Exception";
    private const string GameAssemblyPrefix = "Bastion.";
    private const string ConstructorName = "Constructor";
    private const char GeneratedNameStart = '<';
    private const char GeneratedNameEnd = '>';
    private const char GenericArityMarker = '`';

    private readonly Func<Exception, string> _detailFormatter;

    public SafeExceptionRenderer(Func<Exception, string> detailFormatter)
    {
        ArgumentNullException.ThrowIfNull(detailFormatter);

        _detailFormatter = detailFormatter;
    }

    public void RenderObject(RendererMap rendererMap, object obj, TextWriter writer)
    {
        ArgumentNullException.ThrowIfNull(rendererMap);
        ArgumentNullException.ThrowIfNull(obj);
        ArgumentNullException.ThrowIfNull(writer);

        if (obj is not Exception failure)
        {
            writer.Write(Indentation + UnknownFailure);
            return;
        }

        List<string> parts = ListParts(failure);
        string text = string.Join(PartSeparator, parts);
        writer.Write(Indentation + text);
    }

    private List<string> ListParts(Exception failure)
    {
        string failureName = NameFailure(failure);
        List<string> parts = [$"Failure={failureName}"];
        Exception rootCause = failure.GetBaseException();
        if (!ReferenceEquals(rootCause, failure))
        {
            string causeName = NameFailure(rootCause);
            parts.Add($"Cause={causeName}");
        }

        string detail = FindDetail(failure);
        if (detail.Length > 0)
        {
            parts.Add(detail);
        }

        string origin = DescribeOrigin(failure);
        if (origin.Length > 0)
        {
            parts.Add($"Origin={origin}");
        }

        return parts;
    }

    private static string NameFailure(Exception failure)
    {
        Type failureType = failure.GetType();
        string typeName = RemoveGenericArity(failureType.Name);
        if (!typeName.EndsWith(ExceptionSuffix, StringComparison.Ordinal))
        {
            return typeName;
        }

        string nameWithoutSuffix = typeName[..^ExceptionSuffix.Length];
        return nameWithoutSuffix;
    }

    private string FindDetail(Exception failure)
    {
        List<Exception> chainedFailures = ListChain(failure);
        string detail = chainedFailures
            .Select(_detailFormatter)
            .FirstOrDefault(candidateDetail => candidateDetail.Length > 0, string.Empty);
        return detail;
    }

    private static string DescribeOrigin(Exception failure)
    {
        List<Exception> chainedFailures = ListChain(failure);
        IEnumerable<string> steps = chainedFailures.SelectMany(ListGameStepsOutermostFirst);
        List<string> keptSteps = RemoveRepeats(steps);
        string origin = string.Join(StepSeparator, keptSteps);
        return origin;
    }

    private static List<Exception> ListChain(Exception failure)
    {
        List<Exception> chainedFailures = [];
        Exception? current = failure;
        while (current is not null)
        {
            chainedFailures.Add(current);
            current = current.InnerException;
        }

        return chainedFailures;
    }

    private static IEnumerable<string> ListGameStepsOutermostFirst(Exception failure)
    {
        var stackTrace = new StackTrace(failure, false);
        StackFrame[] frames = stackTrace.GetFrames();
        IEnumerable<string> steps = frames
            .Reverse()
            .Select(frame => frame.GetMethod())
            .OfType<MethodBase>()
            .Where(IsGameMethod)
            .Select(NameStep);
        return steps;
    }

    private static List<string> RemoveRepeats(IEnumerable<string> steps)
    {
        List<string> keptSteps = [];
        foreach (string step in steps)
        {
            bool isRepeated = keptSteps.Count > 0 && keptSteps[^1] == step;
            if (!isRepeated)
            {
                keptSteps.Add(step);
            }
        }

        return keptSteps;
    }

    private static bool IsGameMethod(MethodBase method)
    {
        string assemblyName = method.DeclaringType?.Assembly.GetName().Name ?? string.Empty;
        return assemblyName.StartsWith(GameAssemblyPrefix, StringComparison.Ordinal);
    }

    private static string NameStep(MethodBase method)
    {
        string className = NameClass(method);
        string methodName = NameMethod(method);
        string step = className + ClassSeparator + methodName;
        return step;
    }

    private static string NameClass(MethodBase method)
    {
        Type? type = method.DeclaringType;
        while (type?.DeclaringType is not null && IsGeneratedName(type.Name))
        {
            type = type.DeclaringType;
        }

        string typeName = type?.Name ?? string.Empty;
        return RemoveGenericArity(typeName);
    }

    private static string NameMethod(MethodBase method)
    {
        if (method.IsConstructor)
        {
            return ConstructorName;
        }

        string typeName = method.DeclaringType?.Name ?? string.Empty;
        bool isStateMachineStep = !IsGeneratedName(method.Name) && IsGeneratedName(typeName);
        string generatedName = isStateMachineStep ? typeName : method.Name;
        return ExtractSourceName(generatedName);
    }

    private static string RemoveGenericArity(string typeName)
    {
        string[] nameParts = typeName.Split(GenericArityMarker);
        return nameParts[0];
    }

    private static bool IsGeneratedName(string name)
    {
        return name.StartsWith(GeneratedNameStart);
    }

    private static string ExtractSourceName(string name)
    {
        string withoutStart = name.TrimStart(GeneratedNameStart);
        int endIndex = withoutStart.IndexOf(GeneratedNameEnd);
        if (endIndex <= 0)
        {
            return name;
        }

        string sourceName = withoutStart[..endIndex];
        return sourceName;
    }
}
