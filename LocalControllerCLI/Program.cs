/*
 * Copyright (c) 2014-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of LocalControllerCLI <https://github.com/OpenChargingCloud/LocalControllerCLI>
 *
 * Licensed under the Affero GPL license, Version 3.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.gnu.org/licenses/agpl.html
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using org.GraphDefined.Vanaheimr.Hermod;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.CommandLine;
using cloud.charging.open.protocols.WWCP.Node.Configuration;
using cloud.charging.open.protocols.OCPP.SSH;

using cloud.charging.open.LocalController.CommandLine;

using LC = cloud.charging.open.LocalController.LocalController;

#endregion

namespace cloud.charging.open.LocalController.CLI
{

    /// <summary>
    /// One local controller, with its web interface and a prompt, until 'quit',
    /// Ctrl+C or SIGTERM.
    /// </summary>
    /// <remarks>
    /// What every kind of node's program does is the node's: the switches and
    /// the words -h explains them with, why it could not be set up or could not
    /// start, what goes into the certificate store, the banner and the prompt.
    /// What is left here is the local controller's: what its configuration
    /// holds, its charging station server's port, and what its banner says of
    /// OCPP.
    /// </remarks>
    public class Program
    {

        #region (private static) Usage

        /// <summary>
        /// What -h shows: every node's switches, in a local controller's words.
        /// </summary>
        internal static readonly NodeUsage Usage = new (

            Program:            "LocalControllerCLI",
            Kind:               LC.LocalControllerKind,
            DefaultPort:        LC.DefaultHTTPPort,
            FrontendSources:    "libs/LocalController/LocalController/Frontend",

            ConfigurationSays:  "where the name servers, the time servers, the OCPP identification, the charging station server " +
                               $"and the grid operator's OpenADR VTN of this controller live (default: {WWCPConfigFile.DefaultFileName} below the repository " +
                                "root). Without the file the controller runs on the system defaults; the Configuration pages " +
                                "of the web interface write it, and every change there takes effect at once.",

            CertificateKinds:   LC.CertificateKinds

        );

        #endregion

        #region (private static) WhatToDoAbout(Problem)

        /// <summary>
        /// What somebody can do about the charging station server's port, which
        /// is set in the configuration file rather than with --port; null for
        /// the web interface's, which is every node's.
        /// </summary>
        internal static String? WhatToDoAbout(PortUnavailableException Problem)

            => Problem.Whose == LC.StationServerPort

                   ? "Another copy of this controller already running is the usual answer. Stop it, or give the " +
                     "charging station server another port: \"port\" in the \"webSocketServer\" section of the configuration file."

                   : null;

        #endregion

        #region (private static) KeyPins(Controller)

        /// <summary>
        /// The key pin a charging station pins to reach the station port - the
        /// one of the key presented now - and those of the other keys that have
        /// not ended, a key with a start ahead among them, as more lines of the
        /// station server's: whoever commissions a station reads them here
        /// (Key Pins Specification 0.2, 7.2 and 9). Nothing on an unencrypted
        /// port.
        /// </summary>
        /// <remarks>
        /// The 64 hexadecimal digits without colons: with "key pin " in front
        /// they make a line of 89 columns, and the colon notation would make
        /// one of 120.
        /// </remarks>
        internal static String KeyPins(LC Controller)
        {

            var current = Controller.OCPPServerKeyPin;

            return (current is not null ? $"\nkey pin {current}" : "") +
                   String.Concat(Controller.OCPPServerKeyPins.
                                            Where (keyPin => keyPin != current).
                                            Select(keyPin => $"\nalso pinned {keyPin}"));

        }

        #endregion

        #region (private static) OverSSH(Controller)

        /// <summary>
        /// Where the charging stations connect over SSH, as more lines of the
        /// station server's: the URL on a line of its own, then the subsystem
        /// and how many of them have a key - the host key they pin is the SSH
        /// server's, shown above. Nothing where OCPP over SSH is switched off.
        /// </summary>
        /// <remarks>
        /// With the subsystem beside it, even "ssh://127.0.0.1:22350" made the
        /// line 93 columns wide - and the banner breaks no line of a kind's.
        /// So is the sentence for an SSH server that is off, which was 116.
        /// </remarks>
        internal static String OverSSH(LC Controller)
        {

            if (!Controller.OCPPOverSSHServed)
                return "";

            if (Controller.OCPPServerSSHURL is not String url)
                return "\nOCPP over SSH is switched on, but the SSH server is off:\nno charging station can connect over SSH";

            var withAKey = Controller.WebSocketLogins.Logins.Count(login => login.Enabled && login.HasSSHKey);

            return $"\n{url}\nsubsystem {OCPPSshServer.OCPPSubsystem}, {withAKey} with an SSH key";

        }

        #endregion


        public static async Task<Int32> Main(String[] Arguments)
        {

            Console.OutputEncoding = System.Text.Encoding.UTF8;

            #region Arguments

            // Every node's switches; a local controller has none of its own.
            var arguments = NodeArguments.Parse(Arguments);

            if (arguments.Refused(Usage) is Int32 refused)
                return refused;

            if (arguments.RefuseTheRest(Usage) is Int32 unknown)
                return unknown;

            var root = NodeProgram.RepositoryRoot("LocalControllerCLI.slnx");

            #endregion

            #region The local controller

            LC localController;

            try
            {
                localController = new LC(
                                      HTTPHostname:      arguments.HTTPHostname,
                                      HTTPPort:          arguments.Port,
                                      AccountsPath:      arguments.AccountsPathBelow(root),
                                      ConfigFile:        new WWCPConfigFile(arguments.ConfigFilePathBelow(root)),
                                      Frontend:          arguments.Frontend,
                                      CertificatesPath:  arguments.CertificatesPath,
                                      ConsoleLogLevel:   arguments.ConsoleLogLevel,
                                      LogPath:           arguments.LogPathBelow(root),
                                      BridgeDebugLog:    !arguments.NoTrace,
                                      // The log files over SFTP, unless the configuration
                                      // file says "sftp": false - read by who may read the
                                      // Logs page, and written by nobody.
                                      SSH:               arguments.SSH with { SftpByDefault = true },
                                      Web:               arguments.Web
                                  );
            }
            catch (Exception e)
            {
                return NodeProgram.CouldNotBeSetUp(LC.LocalControllerKind, e, arguments.Verbose);
            }

            await using (localController)
            {

                // What somebody signed in over SSH gets is the local controller's
                // own command line, which it hands to SSH itself.

                if (localController.ImportCertificates(arguments, out _) is Int32 notImported)
                    return notImported;

                if (arguments.ListCertificates)
                    localController.ListCertificates();

                if (await localController.Started(arguments.Verbose, WhatToDoAbout) is Int32 notStarted)
                    return notStarted;

                #region What somebody who just started this needs to know

                foreach (var line in localController.Banner(
                                         OfTheKind: [
                                             ("OCPP node",  $"{localController.Node.Id} ({localController.Node.VendorName} {localController.Node.Model})"),
                                             ("stations",   localController.OCPPServerEnabled
                                                                ? $"{localController.OCPPServerURL}{(localController.OCPPServerTLS ? "" : " (unencrypted)")}, " +
                                                                  $"{localController.WebSocketLogins.EnabledCount} login(s)" +
                                                                  KeyPins(localController) +
                                                                  OverSSH(localController)
                                                                : "switched off - no charging station can connect"),
                                             ("grid",       localController.OpenADREnabled
                                                                ? $"OpenADR VTN {localController.OpenADRSettings.VTNURL} as '{localController.OpenADRSettings.ClientID}'" +
                                                                  (localController.OpenADRLogin.HasSecret ? "" : ", without a client secret") +
                                                                  (localController.OpenADRSettings.InTheClear ? " (unencrypted)" : "")
                                                                : "no OpenADR VTN - no limits of a grid operator")
                                         ]))
                    Console.WriteLine(line);

                #endregion

                #region The command line, until 'quit', Ctrl+C or SIGTERM

                // The node's: a prompt where somebody can type, and waiting
                // where nobody can, with the log sharing the screen.
                await new ControllerCLI(localController).RunUntilStopped();

                #endregion

            }

            #endregion

            return 0;

        }

    }

}
