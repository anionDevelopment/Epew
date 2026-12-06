using Epew.Core.Helper;
using Epew.Core.Verbs;
using GRYLibrary.Core.ExecutePrograms;
using GRYLibrary.Core.ExecutePrograms.WaitingStates;
using GRYLibrary.Core.Logging.GRYLogger;
using GRYLibrary.Core.Logging.GRYLogger.ConcreteLogTargets;
using GRYLibrary.Core.Misc;
using GRYLibrary.Core.Misc.FilePath;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace Epew.Core.Runner
{
    internal class RunWithArgumentsFromCLI :RunBase
    {

        internal const int ExitCodeNoProgramExecuted = 2147393803;
        internal const int ExitCodeTimeout = 2147393804;
        internal const string ProgramName = "Epew";
        private readonly RunCLI _Options;
        private string _Title = null!;
        internal ExternalProgramExecutor _ExternalProgramExecutor = null!;
        private readonly object _OutputFileWriteLock = new();
        public RunWithArgumentsFromCLI(ProgramStarter programStarter, RunCLI options) : base(programStarter)
        {
            this._Options = options;
        }

        /// <summary>
        /// Runs the program specified by the parsed <see cref="RunCLI"/>-options and, depending on
        /// <see cref="RunCLI.NotSynchronous"/>, either returns immediately after starting it or waits for it to
        /// terminate and forwards its result (stdout/stderr/exitcode/process-id, each optionally written to a file).
        /// </summary>
        /// <returns>
        /// If <see cref="RunCLI.NotSynchronous"/> is set: 0 (the process-id is written to <see cref="RunCLI.ProcessIdFile"/> instead, if set).
        /// Otherwise: the exitcode of the executed program, <see cref="ExitCodeTimeout"/> if it was aborted due to the
        /// configured timeout, or <see cref="ExitCodeNoProgramExecuted"/> if the program could not be started at all
        /// (for example because the given workingdirectory does not exist or no program was specified); in that case
        /// the error is logged instead of being thrown further.
        /// </returns>
        protected override int RunImplementation()
        {
            if(this._Options.HideConsoleWindow)
            {
                ConsoleExtensions.HideConsoleWindow();
            }
            if(this._Options.Verbosity == Verbosity.Verbose)
            {
                foreach(GRYLogTarget logtarget in this._ProgramStarter._Log.Configuration.LogTargets)
                {
                    logtarget.LogLevels.Add(LogLevel.Debug);
                }
            }
            Guid executionId = Guid.NewGuid();
            int result = ExitCodeNoProgramExecuted;
            try
            {
                RemoveQuotes(this._Options);
                string argumentForExecution;
                if(this._Options.ArgumentIsBase64Encoded)
                {
                    argumentForExecution = new UTF8Encoding(false).GetString(Convert.FromBase64String(this._Options.Argument));
                }
                else
                {
                    if(string.IsNullOrWhiteSpace(this._Options.Argument))
                    {
                        argumentForExecution = string.Empty;
                    }
                    else
                    {
                        argumentForExecution = this._Options.Argument;
                    }
                }
                string workingDirectory;
                if(string.IsNullOrWhiteSpace(this._Options.Workingdirectory))
                {
                    workingDirectory = Directory.GetCurrentDirectory();
                }
                else
                {
                    if(Directory.Exists(this._Options.Workingdirectory))
                    {
                        workingDirectory = this._Options.Workingdirectory;
                    }
                    else
                    {
                        throw new ArgumentException($"The specified working directory '{this._Options.Workingdirectory}' does not exist.");
                    }
                }
                if(string.IsNullOrWhiteSpace(this._Options.Program))
                {
                    throw new ArgumentException($"No program to execute specified.");
                }

                string commandLineExecutionAsString = $"'{workingDirectory}>{this._Options.Program} {argumentForExecution}'";
                if(string.IsNullOrWhiteSpace(this._Options.Title))
                {
                    this._Title = $"{ProgramName}: {commandLineExecutionAsString}";
                }
                else
                {
                    this._Title = this._Options.Title;
                }
                if(!string.IsNullOrWhiteSpace(this._Options.LogFile))
                {
                    string logFilePath = this._Options.LogFile;
                    if(Utilities.IsRelativeLocalFilePath(logFilePath))
                    {
                        logFilePath = Utilities.ResolveToFullPath(logFilePath, workingDirectory);
                    }
                    foreach(GRYLogTarget target in this._ProgramStarter._Log.Configuration.LogTargets)
                    {
                        if(target is LogFile logFile)
                        {
                            logFile.Enabled = true;
                            logFile.File = AbstractFilePath.FromString(logFilePath);
                            logFile.MaxLogFileSizeInBytes = this._Options.MaximalLogFileSize;
                        }
                    }
                }

                foreach(GRYLogTarget target in this._ProgramStarter._Log.Configuration.LogTargets)
                {
                    target.Format = this._Options.AddLogOverhead ? GRYLogLogFormat.GRYLogFormat : GRYLogLogFormat.OnlyMessage;
                }
                ExternalProgramExecutorConfiguration externalProgramExecutorConfiguration = new ExternalProgramExecutorConfiguration()
                {
                    Program = this._Options.Program,
                    Argument = argumentForExecution,
                    WorkingDirectory = workingDirectory,
                    Verbosity = this._Options.Verbosity,
                    User = this._Options.User,
                    Password = this._Options.Password,
                    CreateWindow = !this._Options.HideConsoleWindow,
                    RedirectStandardInput = false,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    TimeoutInMilliseconds = this._Options.TimeoutInMilliseconds,
                    EnvironmentVariables = ParseEnvironmentVariables(this._Options.EnvironmentVariable),
                };
                if(this._Options.NotSynchronous.HasValue)
                {
                    externalProgramExecutorConfiguration.WaitingState = new RunAsynchronously() { RunDetached = this._Options.NotSynchronous.Value };
                }
                else
                {
                    externalProgramExecutorConfiguration.WaitingState = new RunSynchronously() { ThrowErrorIfExitCodeIsNotZero = false };
                }
                this._ExternalProgramExecutor = new ExternalProgramExecutor(externalProgramExecutorConfiguration)
                {
                    LogObject = this._ProgramStarter._Log
                };
                if(!this._Options.NotSynchronous.HasValue)
                {
                    this.RegisterLiveOutputFileWriting();
                }
                using(IDisposable subNamespace = this._ProgramStarter._Log.UseSubNamespace(this._Options.LogNamespace))
                {
                    this._ExternalProgramExecutor.Run();
                }

                WriteNumberToFile(this._Options.Verbosity, executionId, this._Title, commandLineExecutionAsString, this._ExternalProgramExecutor.ProcessId, "process-id", this._Options.ProcessIdFile);
                if(this._Options.NotSynchronous.HasValue)
                {
                    return 0;
                }
                else
                {
                    Task t = new Task(() =>
                    {
                        this._ExternalProgramExecutor.WaitUntilTerminated();
                        this.ProgramExecutionResultHandler(this._ExternalProgramExecutor, this._Options, executionId, commandLineExecutionAsString);
                    });
                    t.Start();
                    t.Wait();
                    result = this._ExternalProgramExecutor.ExitCode;
                }
            }
            catch(Exception exception)
            {
                this._ProgramStarter._Log.Log($"Error in {ProgramStarter.ProgramName}.", exception);
            }
            return result;
        }
        /// <summary>
        /// Parses the <c>Name=Value</c>-entries of the <c>--EnvironmentVariable</c>-option into a map. Each entry is split
        /// on the first '='; the name must not be empty.
        /// </summary>
        /// <exception cref="ArgumentException">
        /// Will be thrown if an entry does not contain a '=' or has an empty name.
        /// </exception>
        private static IDictionary<string, string> ParseEnvironmentVariables(IEnumerable<string> environmentVariableDefinitions)
        {
            Dictionary<string, string> result = new();
            if(environmentVariableDefinitions == null)
            {
                return result;
            }
            foreach(string environmentVariableDefinition in environmentVariableDefinitions)
            {
                int separatorIndex = environmentVariableDefinition.IndexOf('=');
                if(separatorIndex <= 0)
                {
                    throw new ArgumentException($"The environment-variable-definition '{environmentVariableDefinition}' is not valid. The expected format is 'Name=Value' with a non-empty name.");
                }
                string name = environmentVariableDefinition.Substring(0, separatorIndex);
                string value = environmentVariableDefinition.Substring(separatorIndex + 1);
                result[name] = value;
            }
            return result;
        }
        private static void WriteNumberToFile(Verbosity verbosity, Guid executionId, string title, string commandLineExecutionAsString, int value, string nameOfValue, string? file)
        {
            List<string> fileContent = new()
            {
                value.ToString()
            };
            if(verbosity == Verbosity.Verbose)
            {
                fileContent.Add($"Execution '{title}' ('{commandLineExecutionAsString}') with execution-id {executionId} has {nameOfValue}");
            }
            WriteToFile(file, fileContent.ToArray());
        }
        private static void WriteToFile(string? file, string[] lines)
        {
            if(!string.IsNullOrEmpty(file))
            {
                file = file.Trim().ResolveToFullPath();
                Utilities.EnsureFileExists(file);
                File.AppendAllLines(file, lines, new UTF8Encoding(false));
            }
        }
        /// <summary>
        /// Subscribes to the per-line-events of the <see cref="ExternalProgramExecutor"/> so that each received
        /// standard-output-line and standard-error-line is appended to its target-file (<see cref="RunCLI.StdOutFile"/>
        /// respectively <see cref="RunCLI.StdErrFile"/>) at the moment it is received while the program is still running,
        /// instead of only after the program has terminated.
        /// </summary>
        private void RegisterLiveOutputFileWriting()
        {
            if(!string.IsNullOrEmpty(this._Options.StdOutFile))
            {
                string stdOutFilePath = this._Options.StdOutFile.Trim().ResolveToFullPath();
                this._ExternalProgramExecutor.StandardOutputLineReceivedEvent += (sender, line) => this.AppendLineToOutputFile(stdOutFilePath, line);
            }
            if(!string.IsNullOrEmpty(this._Options.StdErrFile))
            {
                string stdErrFilePath = this._Options.StdErrFile.Trim().ResolveToFullPath();
                this._ExternalProgramExecutor.StandardErrorLineReceivedEvent += (sender, line) => this.AppendLineToOutputFile(stdErrFilePath, line);
            }
        }
        /// <summary>
        /// Appends a single already-resolved line to the given file. The write is serialized with a lock because the
        /// standard-output-events and the standard-error-events can be raised concurrently on internal threads of the
        /// <see cref="ExternalProgramExecutor"/>.
        /// </summary>
        private void AppendLineToOutputFile(string resolvedFilePath, string line)
        {
            lock(this._OutputFileWriteLock)
            {
                Utilities.EnsureFileExists(resolvedFilePath);
                File.AppendAllLines(resolvedFilePath, new string[] { line }, new UTF8Encoding(false));
            }
        }
        /// <summary>
        /// Ensures that the given output-file exists even if the program produced no line on the corresponding stream,
        /// so that the presence of the file does not depend on whether the program wrote anything.
        /// </summary>
        private static void EnsureOutputFileExists(string? file)
        {
            if(!string.IsNullOrEmpty(file))
            {
                Utilities.EnsureFileExists(file.Trim().ResolveToFullPath());
            }
        }
        private int ProgramExecutionResultHandler(ExternalProgramExecutor externalProgramExecutor, RunCLI options, Guid executionId, string commandLineExecutionAsString)
        {
            try
            {
                int result;
                if(externalProgramExecutor.ProcessWasAbortedDueToTimeout)
                {
                    result = ExitCodeTimeout;
                }
                else
                {
                    result = externalProgramExecutor.ExitCode;
                }
                // The standard-output-lines and standard-error-lines were already written incrementally during the
                // execution (see RegisterLiveOutputFileWriting). Here only the existence of the files is ensured so that
                // an empty file is still created when the program produced no output on the respective stream.
                EnsureOutputFileExists(options.StdOutFile);
                EnsureOutputFileExists(options.StdErrFile);
                WriteNumberToFile(options.Verbosity, executionId, this._Title, commandLineExecutionAsString, result, "exit-code", options.ExitCodeFile);
                return result;
            }
            finally
            {
                externalProgramExecutor.Dispose();
            }
        }

        private static void RemoveQuotes(RunCLI options)
        {
            options.Argument = TrimQuotes(options.Argument);
            options.Program = TrimQuotes(options.Program);
            options.Workingdirectory = TrimQuotes(options.Workingdirectory);
            options.LogFile = TrimQuotes(options.LogFile);
            options.ExitCodeFile = TrimQuotes(options.ExitCodeFile);
            options.ProcessIdFile = TrimQuotes(options.ProcessIdFile);
            options.StdOutFile = TrimQuotes(options.StdOutFile);
            options.StdErrFile = TrimQuotes(options.StdErrFile);
            options.Title = TrimQuotes(options.Title);
            options.LogNamespace = TrimQuotes(options.LogNamespace);
        }

        private static string TrimQuotes(string? argument)
        {
            if(argument == null)
            {
                return string.Empty;
            }
            else
            {
                return Utilities.EnsurePathHasNoLeadingOrTrailingQuotes(argument.Trim()).Trim();
            }
        }
    }
}
