using System;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using Directory = System.IO.Directory;
using File = System.IO.File;
using Path = System.IO.Path;
using UnityEngine;
using WebSocketSharp;
using WebSocketSharp.Server;

namespace Tripo3D.UnityBridge.Editor
{
    /// <summary>
    /// WebSocket server using websocket-sharp library
    /// </summary>
    public class WebSocketSharpServer
    {
        private WebSocketServer _server;
        private bool _isRunning;
        private readonly FileTransferManager _transferManager = new FileTransferManager();
        
        public event Action<bool> OnConnectionStatusChanged;
        public event Action<float> OnProgressUpdate;
        public event Action<string, string, int, int> OnFileTransferStarted;

        public bool IsRunning => _isRunning;

        public void Start()
        {
            if (_isRunning)
            {
                LogHelper.Log("Server already running");
                return;
            }

            try
            {
                // Setup static context for behavior class
                TripoWebSocketBehavior.FileTransferManager = _transferManager;
                TripoWebSocketBehavior.PendingImportsDirectory = Path.Combine(
                    UnityEngine.Application.temporaryCachePath, "TripoUnityBridge", "ImportQueue");
                Directory.CreateDirectory(TripoWebSocketBehavior.PendingImportsDirectory);
                TripoWebSocketBehavior.OnConnectionChanged = (connected) =>
                {
                    UnityEditor.EditorApplication.delayCall += () => OnConnectionStatusChanged?.Invoke(connected);
                };
                TripoWebSocketBehavior.OnProgressChanged = (progress) =>
                {
                    UnityEditor.EditorApplication.delayCall += () => OnProgressUpdate?.Invoke(progress);
                };
                TripoWebSocketBehavior.OnFileTransferStart = (fileId, fileName, chunkIndex, chunkTotal) =>
                {
                    UnityEditor.EditorApplication.delayCall += () => OnFileTransferStarted?.Invoke(fileId, fileName, chunkIndex, chunkTotal);
                };
                
                string url = $"ws://{ProtocolConstants.SERVER_HOST}:{ProtocolConstants.SERVER_PORT}";
                _server = new WebSocketServer(url);
                _server.AddWebSocketService<TripoWebSocketBehavior>("/");
                
                _server.Start();
                _isRunning = true;
                
                LogHelper.Log($"WebSocket server started on {url}");
                LogHelper.Log("Waiting for client connections...");
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Failed to start server: {ex.Message}");
                Stop();
            }
        }

        public void Stop()
        {
            if (!_isRunning)
                return;

            try
            {
                _server?.Stop();
                _transferManager.Clear();
                _isRunning = false;
                
                OnConnectionStatusChanged?.Invoke(false);
                LogHelper.Log("WebSocket server stopped");
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Stop error: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// WebSocket behavior for handling client connections
    /// </summary>
    public class TripoWebSocketBehavior : WebSocketBehavior
    {
        // Static shared state (set by WebSocketSharpServer)
        public static FileTransferManager FileTransferManager { get; set; }
        public static string PendingImportsDirectory { get; set; }
        public static Action<bool> OnConnectionChanged { get; set; }
        public static Action<float> OnProgressChanged { get; set; }
        public static Action<string, string, int, int> OnFileTransferStart { get; set; }

        private static readonly Queue<QueuedImport> ImportQueue = new Queue<QueuedImport>();
        private static readonly object ImportQueueLock = new object();
        private static bool _isImporting;
        private static bool _importCallbackScheduled;

        private sealed class QueuedImport
        {
            public string FileId;
            public string FileName;
            public string FileType;
            public string PayloadPath;
        }

        protected override void OnOpen()
        {
            LogHelper.Log($"Client connected: {ID}");
            OnConnectionChanged?.Invoke(true);
            
            // Send handshake acknowledgment
            var ackMessage = new HandshakeAckMessage
            {
                payload = new HandshakeAckPayload
                {
                    success = true,
                    clientName = ProtocolConstants.CLIENT_NAME,
                    dccVersion = UnityEngine.Application.unityVersion,
                    pluginVersion = ProtocolConstants.PROTOCOL_VERSION,
                    protocolVersion = ProtocolConstants.PROTOCOL_VERSION
                }
            };
            
            Send(JsonUtility.ToJson(ackMessage));
        }

        protected override void OnClose(CloseEventArgs e)
        {
            LogHelper.Log($"Client disconnected: {ID} (Code: {e.Code}, Reason: {e.Reason})");
            OnConnectionChanged?.Invoke(false);
        }

        protected override void OnError(ErrorEventArgs e)
        {
            LogHelper.Error(e.Message);
        }

        protected override void OnMessage(MessageEventArgs e)
        {
            try
            {
                if (e.IsText)
                {
                    ProcessTextMessage(e.Data);
                }
                else if (e.IsBinary)
                {
                    ProcessBinaryMessage(e.RawData);
                }
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Message processing error: {ex.Message}");
            }
        }

        private void ProcessTextMessage(string message)
        {
            try
            {
                var baseMessage = JsonUtility.FromJson<WebSocketMessage>(message);
                
                if (baseMessage.type == ProtocolConstants.MSG_HANDSHAKE)
                {
                    var handshake = JsonUtility.FromJson<HandshakeMessage>(message);
                    LogHelper.Log($"Handshake from {handshake.payload.clientName}");
                }
                else if (baseMessage.type == ProtocolConstants.MSG_PING)
                {
                    // LogHelper.Log("Ping received, sending pong...");
                    var pongMessage = new PongMessage();
                    Send(JsonUtility.ToJson(pongMessage));
                    // LogHelper.Log("Pong sent");
                }
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Text message error: {ex.Message}");
            }
        }

        private void ProcessBinaryMessage(byte[] data)
        {
            try
            {
                // Find JSON end
                int jsonEnd = FindJsonEnd(data);
                if (jsonEnd <= 0)
                {
                    LogHelper.Log("Invalid binary message format");
                    SendError("", 0, ProtocolConstants.ERROR_INVALID_JSON);
                    return;
                }
                
                string jsonString = Encoding.UTF8.GetString(data, 0, jsonEnd);
                
                // Check message type first
                var baseMessage = JsonUtility.FromJson<WebSocketMessage>(jsonString);
                
                // Handle ping message in binary format
                if (baseMessage.type == ProtocolConstants.MSG_PING)
                {
                    // LogHelper.Log("Ping received (binary format), sending pong...");
                    var pongMessage = new PongMessage();
                    Send(JsonUtility.ToJson(pongMessage));
                    // LogHelper.Log("Pong sent");
                    return;
                }

                // Handle handshake message in binary format
                if (baseMessage.type == ProtocolConstants.MSG_HANDSHAKE)
                {
                    var handshake = JsonUtility.FromJson<HandshakeMessage>(jsonString);
                    // LogHelper.Log($"Handshake from {handshake.payload?.clientName} (binary format)");
                    return;
                }

                // Only handle file transfer messages
                if (baseMessage.type != ProtocolConstants.MSG_FILE_TRANSFER)
                {
                    LogHelper.Log($"Ignoring unknown binary message type: {baseMessage.type}");
                    return;
                }

                // Handle file transfer
                var transferMessage = JsonUtility.FromJson<FileTransferMessage>(jsonString);
                var payload = transferMessage?.payload;

                if (payload == null)
                {
                    LogHelper.Error("Binary message error: payload is null");
                    SendError("", 0, ProtocolConstants.ERROR_INVALID_JSON);
                    return;
                }

                if (string.IsNullOrEmpty(payload.fileId))
                {
                    LogHelper.Error($"Binary message error: fileId is null or empty. JSON: {jsonString}");
                    SendError("", 0, ProtocolConstants.ERROR_INVALID_JSON);
                    return;
                }

                // Extract binary data
                byte[] chunkData = new byte[data.Length - jsonEnd];
                Array.Copy(data, jsonEnd, chunkData, 0, chunkData.Length);
                
                // Report progress
                if (payload.chunkIndex == 0)
                {
                    OnFileTransferStart?.Invoke(payload.fileId, payload.fileName, payload.chunkIndex, payload.chunkTotal);
                }
                
                float progress = (float)payload.chunkIndex / payload.chunkTotal;
                OnProgressChanged?.Invoke(progress);
                
                // Store chunk
                FileTransferManager.AddChunk(payload.fileId, payload.fileName, payload.fileType,
                    payload.chunkIndex, payload.chunkTotal, chunkData);
                
                // Send ACK
                var ackMessage = new FileTransferAckMessage
                {
                    payload = new FileTransferAckPayload
                    {
                        success = true,
                        fileId = payload.fileId,
                        fileIndex = payload.chunkIndex
                    }
                };
                Send(JsonUtility.ToJson(ackMessage));
                
                // Check if complete
                if (FileTransferManager.IsComplete(payload.fileId))
                {
                    LogHelper.Log($"File transfer complete: {payload.fileName}");
                    
                    // Assemble and immediately remove session to prevent duplicate imports
                    // if the same fileId is re-transferred before delayCall fires
                    byte[] fileData = FileTransferManager.AssembleFile(payload.fileId);
                    FileTransferManager.RemoveSession(payload.fileId);

                    QueueFileForImport(payload.fileId, payload.fileName, payload.fileType, fileData);
                }
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Binary message error: {ex.Message}");
                SendError("", 0, ProtocolConstants.ERROR_PROCESSING);
            }
        }

        private void QueueFileForImport(string fileId, string fileName, string fileType, byte[] fileData)
        {
            string payloadPath = null;
            int queuePosition;
            try
            {
                if (string.IsNullOrEmpty(PendingImportsDirectory))
                    throw new InvalidOperationException("Import queue is not initialized");

                Directory.CreateDirectory(PendingImportsDirectory);
                payloadPath = Path.Combine(PendingImportsDirectory, Guid.NewGuid().ToString("N") + ".queue");

                // Persist the completed transfer before acknowledging it, so a queue of
                // large models does not keep every payload in memory while Unity imports.
                File.WriteAllBytes(payloadPath, fileData);

                lock (ImportQueueLock)
                {
                    ImportQueue.Enqueue(new QueuedImport
                    {
                        FileId = fileId,
                        FileName = fileName,
                        FileType = fileType,
                        PayloadPath = payloadPath
                    });

                    queuePosition = ImportQueue.Count + (_isImporting ? 1 : 0);
                }
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(payloadPath) && File.Exists(payloadPath))
                {
                    try
                    {
                        File.Delete(payloadPath);
                    }
                    catch (Exception cleanupException)
                    {
                        LogHelper.Error($"Queue cleanup error: {cleanupException.Message}");
                    }
                }

                LogHelper.Error($"Could not queue {fileName}: {ex.Message}");
                var failedMessage = new ImportCompleteMessage
                {
                    payload = new ImportCompletePayload
                    {
                        fileId = fileId,
                        success = false,
                        message = $"Could not queue file: {ex.Message}"
                    }
                };
                try
                {
                    Send(JsonUtility.ToJson(failedMessage));
                }
                catch (Exception sendException)
                {
                    LogHelper.Error($"Could not send queue failure to Tripo: {sendException.Message}");
                }
                return;
            }

            LogHelper.Log($"Queued for Unity import (position {queuePosition}): {fileName}");

            // Tripo can start transferring the next model while Unity imports this
            // one. The payload is already safely stored in the local queue.
            try
            {
                var completeMessage = new FileTransferCompleteMessage
                {
                    payload = new FileTransferCompletePayload
                    {
                        fileId = fileId,
                        status = "importing",
                        message = $"File received and queued for Unity import (position {queuePosition})"
                    }
                };
                Send(JsonUtility.ToJson(completeMessage));

                var acceptedMessage = new ImportCompleteMessage
                {
                    payload = new ImportCompletePayload
                    {
                        fileId = fileId,
                        success = true,
                        message = "File safely queued for Unity import"
                    }
                };
                Send(JsonUtility.ToJson(acceptedMessage));
            }
            catch (Exception ex)
            {
                // Keep processing the durable queue entry even if the Tripo client
                // disconnects before receiving the acknowledgement.
                LogHelper.Error($"Model queued, but Tripo acknowledgement failed: {ex.Message}");
            }
            finally
            {
                ScheduleNextImport();
            }
        }

        private static void ScheduleNextImport()
        {
            bool shouldSchedule = false;
            lock (ImportQueueLock)
            {
                if (!_isImporting && !_importCallbackScheduled && ImportQueue.Count > 0)
                {
                    _importCallbackScheduled = true;
                    shouldSchedule = true;
                }
            }

            if (shouldSchedule)
                UnityEditor.EditorApplication.delayCall += ProcessNextQueuedImport;
        }

        private static void ProcessNextQueuedImport()
        {
            QueuedImport queuedImport;
            lock (ImportQueueLock)
            {
                _importCallbackScheduled = false;
                if (_isImporting || ImportQueue.Count == 0)
                    return;

                _isImporting = true;
                queuedImport = ImportQueue.Dequeue();
            }

            try
            {
                LogHelper.Log($"Starting queued import: {queuedImport.FileName}");
                byte[] fileData = File.ReadAllBytes(queuedImport.PayloadPath);
                ProcessReceivedFile(queuedImport.FileId, queuedImport.FileName, queuedImport.FileType, fileData);
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Queued import failed for {queuedImport.FileName}: {ex.Message}");
            }
            finally
            {
                try
                {
                    if (File.Exists(queuedImport.PayloadPath))
                        File.Delete(queuedImport.PayloadPath);
                }
                catch (Exception ex)
                {
                    LogHelper.Error($"Queue cleanup error: {ex.Message}");
                }

                lock (ImportQueueLock)
                    _isImporting = false;

                ScheduleNextImport();
            }
        }

        private static void ProcessReceivedFile(string fileId, string fileName, string fileType, byte[] fileData)
        {
            try
            {
                var importer = new ModelImporter();
                importer.OnProgressUpdate += (progress) => OnProgressChanged?.Invoke(progress);

                bool success = importer.ImportModel(fileId, fileName, fileType, fileData);
                if (success)
                    LogHelper.Log($"Import complete: {fileName}");
                else
                    LogHelper.Error($"Import failed: {fileName}");
            }
            catch (Exception ex)
            {
                LogHelper.Error($"Import error for {fileName}: {ex.Message}");
            }
        }

        private void SendError(string fileId, int fileIndex, int code)
        {
            var ackMessage = new FileTransferAckMessage
            {
                payload = new FileTransferAckPayload
                {
                    success = false,
                    fileId = fileId,
                    fileIndex = fileIndex,
                    code = code
                }
            };
            
            Send(JsonUtility.ToJson(ackMessage));
        }

        private int FindJsonEnd(byte[] data)
        {
            int braceCount = 0;
            bool inString = false;
            bool escape = false;
            
            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] >= 128) continue;
                
                char c = (char)data[i];
                
                if (escape)
                {
                    escape = false;
                    continue;
                }
                
                if (c == '\\')
                {
                    escape = true;
                    continue;
                }
                
                if (c == '"')
                {
                    inString = !inString;
                    continue;
                }
                
                if (!inString)
                {
                    if (c == '{')
                    {
                        braceCount++;
                    }
                    else if (c == '}')
                    {
                        braceCount--;
                        if (braceCount == 0)
                        {
                            return i + 1;
                        }
                    }
                }
            }
            
            return -1;
        }
    }
}
