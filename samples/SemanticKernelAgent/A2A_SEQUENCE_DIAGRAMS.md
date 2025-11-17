# A2A Protocol Sequence Diagrams with app.MapA2A

## Overview
This document provides detailed sequence diagrams for the A2A (Agent-to-Agent) protocol implementation using `app.MapA2A` in ASP.NET Core.

---

## 1. Complete Message Flow - Task-Based (Non-Streaming)

```
┌──────┐         ┌─────────────┐      ┌──────────────────┐      ┌─────────────┐      ┌─────────────────────┐
│Client│         │ASP.NET Core │      │A2AJsonRpc        │      │TaskManager  │      │SemanticKernel       │
│      │         │Endpoint     │      │Processor         │      │             │      │TravelAgent          │
└──┬───┘         └──────┬──────┘      └────────┬─────────┘      └──────┬──────┘      └──────────┬──────────┘
   │                    │                      │                       │                        │
   │  POST /travelagent │                      │                       │                        │
   │  JSON-RPC Request  │                      │                       │                        │
   ├───────────────────►│                      │                       │                        │
   │                    │                      │                       │                        │
   │                    │  MapPost handler     │                       │                        │
   │                    │  invoked             │                       │                        │
   │                    │                      │                       │                        │
   │                    │ ProcessRequestAsync()│                       │                        │
   │                    ├─────────────────────►│                       │                        │
   │                    │                      │                       │                        │
   │                    │                      │ Deserialize           │                        │
   │                    │                      │ JSON-RPC Request      │                        │
   │                    │                      │ (method, params, id)  │                        │
   │                    │                      │                       │                        │
   │                    │                      │ SingleResponseAsync() │                        │
   │                    │                      │ (method=message/send) │                        │
   │                    │                      │                       │                        │
   │                    │                      │ SendMessageAsync()    │                        │
   │                    │                      ├──────────────────────►│                        │
   │                    │                      │                       │                        │
   │                    │                      │                       │ Check if taskId exists │
   │                    │                      │                       │ in params              │
   │                    │                      │                       │                        │
   │                    │                      │                       │───┐                    │
   │                    │                      │                       │   │ No taskId          │
   │                    │                      │                       │   │ Create new task    │
   │                    │                      │                       │◄──┘                    │
   │                    │                      │                       │                        │
   │                    │                      │                       │ CreateTaskAsync()      │
   │                    │                      │                       │ - Generate task ID     │
   │                    │                      │                       │ - Set state: Submitted │
   │                    │                      │                       │ - Store in TaskStore   │
   │                    │                      │                       │                        │
   │                    │                      │                       │ Add message to         │
   │                    │                      │                       │ task.History           │
   │                    │                      │                       │                        │
   │                    │                      │                       │ OnTaskCreated callback │
   │                    │                      │                       ├───────────────────────►│
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ ExecuteAgentTaskAsync()
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ UpdateStatusAsync()
   │                    │                      │                       │                        │ (state: Working)
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │                       │ Update TaskStore       │
   │                    │                      │                       │ status: Working        │
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ Get user message
   │                    │                      │                       │                        │ from task.History
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ Invoke Semantic
   │                    │                      │                       │                        │ Kernel agent
   │                    │                      │                       │                        │ with message
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │───┐
   │                    │                      │                       │                        │   │ Agent processes
   │                    │                      │                       │                        │   │ - Calls plugins
   │                    │                      │                       │                        │   │ - Gets currency
   │                    │                      │                       │                        │   │ - Generates response
   │                    │                      │                       │                        │◄──┘
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ ReturnArtifactAsync()
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │                       │ Add artifact to        │
   │                    │                      │                       │ task.Artifacts         │
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ UpdateStatusAsync()
   │                    │                      │                       │                        │ (state: Completed,
   │                    │                      │                       │                        │  final: true)
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │                       │ Update TaskStore       │
   │                    │                      │                       │ status: Completed      │
   │                    │                      │                       │                        │
   │                    │                      │  Return AgentTask     │                        │
   │                    │                      │  (with history,       │                        │
   │                    │                      │   artifacts, status)  │                        │
   │                    │                      │◄──────────────────────┤                        │
   │                    │                      │                       │                        │
   │                    │                      │ Create JSON-RPC       │                        │
   │                    │                      │ Response with task    │                        │
   │                    │                      │                       │                        │
   │                    │  JsonRpcResponse     │                       │                        │
   │                    │◄─────────────────────┤                       │                        │
   │                    │                      │                       │                        │
   │  HTTP 200 OK       │                      │                       │                        │
   │  JSON-RPC Response │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │  {                 │                      │                       │                        │
   │    "id": "3",      │                      │                       │                        │
   │    "result": {     │                      │                       │                        │
   │      "task": {     │                      │                       │                        │
   │        "id": "...",│                      │                       │                        │
   │        "status": { │                      │                       │                        │
   │          "state":  │                      │                       │                        │
   │          "completed"│                     │                       │                        │
   │        },          │                      │                       │                        │
   │        "artifacts": [│                    │                       │                        │
   │          {...}     │                      │                       │                        │
   │        ]           │                      │                       │                        │
   │      }             │                      │                       │                        │
   │    }               │                      │                       │                        │
   │  }                 │                      │                       │                        │
   │                    │                      │                       │                        │
```

---

## 2. Streaming Message Flow with Server-Sent Events (SSE)

```
┌──────┐         ┌─────────────┐      ┌──────────────────┐      ┌─────────────┐      ┌─────────────────────┐
│Client│         │ASP.NET Core │      │A2AJsonRpc        │      │TaskManager  │      │SemanticKernel       │
│      │         │Endpoint     │      │Processor         │      │             │      │TravelAgent          │
└──┬───┘         └──────┬──────┘      └────────┬─────────┘      └──────┬──────┘      └──────────┬──────────┘
   │                    │                      │                       │                        │
   │  POST /travelagent │                      │                       │                        │
   │  JSON-RPC Request  │                      │                       │                        │
   │  (method=message/  │                      │                       │                        │
   │   stream)          │                      │                       │                        │
   ├───────────────────►│                      │                       │                        │
   │                    │                      │                       │                        │
   │                    │ ProcessRequestAsync()│                       │                        │
   │                    ├─────────────────────►│                       │                        │
   │                    │                      │                       │                        │
   │                    │                      │ IsStreamingMethod()   │                        │
   │                    │                      │ = true                │                        │
   │                    │                      │                       │                        │
   │                    │                      │ StreamResponse()      │                        │
   │                    │                      │                       │                        │
   │                    │                      │ SendMessageStreamingAsync()                     │
   │                    │                      ├──────────────────────►│                        │
   │                    │                      │                       │                        │
   │                    │                      │                       │ CreateTaskAsync()      │
   │                    │                      │                       │                        │
   │                    │                      │                       │ Create                 │
   │                    │                      │                       │ TaskUpdateEvent        │
   │                    │                      │                       │ Enumerator             │
   │                    │                      │                       │                        │
   │                    │                      │                       │ NotifyEvent(task)      │
   │                    │                      │                       │                        │
   │  HTTP 200 OK       │                      │                       │                        │
   │  Content-Type:     │                      │                       │                        │
   │  text/event-stream │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │                    │                      │                       │                        │
   │  SSE Event 1       │◄─────────────────────┼───────────────────────┤                        │
   │  (Initial Task)    │  JsonRpcStreamedResult│   IAsyncEnumerable   │                        │
   │◄───────────────────┤  yields first event  │                       │                        │
   │  data: {           │                      │                       │                        │
   │    "id": "3",      │                      │                       │                        │
   │    "result": {     │                      │                       │                        │
   │      "task": {     │                      │                       │                        │
   │        "id": "...",│                      │                       │                        │
   │        "status": { │                      │                       │                        │
   │          "state":  │                      │                       │                        │
   │          "submitted"│                     │                       │                        │
   │        }           │                      │                       │                        │
   │      }             │                      │                       │                        │
   │    }               │                      │                       │                        │
   │  }                 │                      │                       │                        │
   │                    │                      │                       │                        │
   │                    │                      │                       │ OnTaskCreated()        │
   │                    │                      │                       ├───────────────────────►│
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ UpdateStatusAsync()
   │                    │                      │                       │                        │ (Working)
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │                       │ Notify enumerator      │
   │                    │                      │                       │ with status event      │
   │                    │                      │                       │                        │
   │  SSE Event 2       │◄─────────────────────┼───────────────────────┤                        │
   │  (Status Update)   │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │  data: {           │                      │                       │                        │
   │    "id": "3",      │                      │                       │                        │
   │    "result": {     │                      │                       │                        │
   │      "event": {    │                      │                       │                        │
   │        "kind":     │                      │                       │                        │
   │         "taskStatusUpdate",                │                       │                        │
   │        "status": { │                      │                       │                        │
   │          "state":  │                      │                       │                        │
   │          "working" │                      │                       │                        │
   │        }           │                      │                       │                        │
   │      }             │                      │                       │                        │
   │    }               │                      │                       │                        │
   │  }                 │                      │                       │                        │
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ Process message
   │                    │                      │                       │                        │ Invoke SK agent
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ ReturnArtifactAsync()
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │                       │ Notify enumerator      │
   │                    │                      │                       │ with artifact event    │
   │                    │                      │                       │                        │
   │  SSE Event 3       │◄─────────────────────┼───────────────────────┤                        │
   │  (Artifact)        │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │  data: {           │                      │                       │                        │
   │    "id": "3",      │                      │                       │                        │
   │    "result": {     │                      │                       │                        │
   │      "event": {    │                      │                       │                        │
   │        "kind":     │                      │                       │                        │
   │         "taskArtifactUpdate",              │                       │                        │
   │        "artifact": {│                     │                       │                        │
   │          "parts": [{│                     │                       │                        │
   │            "text": "..."│                 │                       │                        │
   │          }]        │                      │                       │                        │
   │        }           │                      │                       │                        │
   │      }             │                      │                       │                        │
   │    }               │                      │                       │                        │
   │  }                 │                      │                       │                        │
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ UpdateStatusAsync()
   │                    │                      │                       │                        │ (Completed, final)
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │                       │ NotifyFinalEvent()     │
   │                    │                      │                       │                        │
   │  SSE Event 4       │◄─────────────────────┼───────────────────────┤                        │
   │  (Final Status)    │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │  data: {           │                      │                       │                        │
   │    "id": "3",      │                      │                       │                        │
   │    "result": {     │                      │                       │                        │
   │      "event": {    │                      │                       │                        │
   │        "kind":     │                      │                       │                        │
   │         "taskStatusUpdate",                │                       │                        │
   │        "status": { │                      │                       │                        │
   │          "state":  │                      │                       │                        │
   │          "completed"│                     │                       │                        │
   │        },          │                      │                       │                        │
   │        "final": true│                     │                       │                        │
   │      }             │                      │                       │                        │
   │    }               │                      │                       │                        │
   │  }                 │                      │                       │                        │
   │                    │                      │                       │                        │
   │  [Stream closes]   │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │                    │                      │                       │                        │
```

---

## 3. Agent Card Discovery Flow

```
┌──────┐         ┌─────────────┐      ┌─────────────┐      ┌─────────────────────┐
│Client│         │ASP.NET Core │      │TaskManager  │      │SemanticKernel       │
│      │         │Endpoint     │      │             │      │TravelAgent          │
└──┬───┘         └──────┬──────┘      └──────┬──────┘      └──────────┬──────────┘
   │                    │                    │                        │
   │  GET /.well-known/ │                    │                        │
   │  agent-card.json   │                    │                        │
   ├───────────────────►│                    │                        │
   │                    │                    │                        │
   │                    │ MapGet handler     │                        │
   │                    │ invoked            │                        │
   │                    │                    │                        │
   │                    │ Build agentUrl     │                        │
   │                    │ from request       │                        │
   │                    │ (scheme + host +   │                        │
   │                    │  path)             │                        │
   │                    │                    │                        │
   │                    │ OnAgentCardQuery() │                        │
   │                    ├───────────────────►│                        │
   │                    │                    │                        │
   │                    │                    │ GetAgentCardAsync()    │
   │                    │                    ├───────────────────────►│
   │                    │                    │                        │
   │                    │                    │                        │ Read agent.json
   │                    │                    │                        │ from disk
   │                    │                    │                        │
   │                    │                    │                        │ Deserialize to
   │                    │                    │                        │ AgentCard
   │                    │                    │                        │
   │                    │                    │                        │ Update URL with
   │                    │                    │                        │ agentUrl param
   │                    │                    │                        │
   │                    │                    │  Return AgentCard      │
   │                    │                    │◄───────────────────────┤
   │                    │                    │  {                     │
   │                    │                    │    name: "...",        │
   │                    │                    │    description: "...", │
   │                    │                    │    skills: [...],      │
   │                    │                    │    capabilities: {...} │
   │                    │                    │  }                     │
   │                    │                    │                        │
   │                    │  Return AgentCard  │                        │
   │                    │◄───────────────────┤                        │
   │                    │                    │                        │
   │  HTTP 200 OK       │                    │                        │
   │  Content-Type:     │                    │                        │
   │  application/json  │                    │                        │
   │◄───────────────────┤                    │                        │
   │  {                 │                    │                        │
   │    "name": "SK     │                    │                        │
   │     Travel Agent", │                    │                        │
   │    "description":  │                    │                        │
   │     "...",         │                    │                        │
   │    "url": "http:// │                    │                        │
   │     localhost:5000/│                    │                        │
   │     travelagent",  │                    │                        │
   │    "version": "1.0"│                    │                        │
   │    "skills": [     │                    │                        │
   │      {             │                    │                        │
   │        "id": "...", │                   │                        │
   │        "name": "...",│                  │                        │
   │        "examples": [│                   │                        │
   │          "..."     │                    │                        │
   │        ]           │                    │                        │
   │      }             │                    │                        │
   │    ]               │                    │                        │
   │  }                 │                    │                        │
   │                    │                    │                        │
```

---

## 4. Task Resubscription Flow (Reconnecting to Existing Task)

```
┌──────┐         ┌─────────────┐      ┌──────────────────┐      ┌─────────────┐
│Client│         │ASP.NET Core │      │A2AJsonRpc        │      │TaskManager  │
│      │         │Endpoint     │      │Processor         │      │             │
└──┬───┘         └──────┬──────┘      └────────┬─────────┘      └──────┬──────┘
   │                    │                      │                       │
   │  POST /travelagent │                      │                       │
   │  JSON-RPC Request  │                      │                       │
   │  (method=task/     │                      │                       │
   │   subscribe)       │                      │                       │
   │  {                 │                      │                       │
   │    "id": "existing"│                      │                       │
   │  }                 │                      │                       │
   ├───────────────────►│                      │                       │
   │                    │                      │                       │
   │                    │ ProcessRequestAsync()│                       │
   │                    ├─────────────────────►│                       │
   │                    │                      │                       │
   │                    │                      │ IsStreamingMethod()   │
   │                    │                      │ = true                │
   │                    │                      │                       │
   │                    │                      │ StreamResponse()      │
   │                    │                      │                       │
   │                    │                      │ SubscribeToTaskAsync()│
   │                    │                      ├──────────────────────►│
   │                    │                      │                       │
   │                    │                      │                       │ Find existing
   │                    │                      │                       │ TaskUpdateEvent
   │                    │                      │                       │ Enumerator for
   │                    │                      │                       │ this task ID
   │                    │                      │                       │
   │                    │                      │  Return enumerator    │
   │                    │                      │◄──────────────────────┤
   │                    │                      │                       │
   │  HTTP 200 OK       │                      │                       │
   │  Content-Type:     │                      │                       │
   │  text/event-stream │                      │                       │
   │◄───────────────────┤                      │                       │
   │                    │                      │                       │
   │  [Receives events  │◄─────────────────────┤                       │
   │   from existing    │  JsonRpcStreamedResult│                      │
   │   task stream]     │  yields events       │                       │
   │                    │                      │                       │
   │  SSE events...     │                      │                       │
   │◄───────────────────┤                      │                       │
   │                    │                      │                       │
```

---

## 5. Task Cancellation Flow

```
┌──────┐         ┌─────────────┐      ┌──────────────────┐      ┌─────────────┐      ┌─────────────────────┐
│Client│         │ASP.NET Core │      │A2AJsonRpc        │      │TaskManager  │      │SemanticKernel       │
│      │         │Endpoint     │      │Processor         │      │             │      │TravelAgent          │
└──┬───┘         └──────┬──────┘      └────────┬─────────┘      └──────┬──────┘      └──────────┬──────────┘
   │                    │                      │                       │                        │
   │  POST /travelagent │                      │                       │                        │
   │  JSON-RPC Request  │                      │                       │                        │
   │  (method=task/     │                      │                       │                        │
   │   cancel)          │                      │                       │                        │
   │  {                 │                      │                       │                        │
   │    "id": "task123" │                      │                       │                        │
   │  }                 │                      │                       │                        │
   ├───────────────────►│                      │                       │                        │
   │                    │                      │                       │                        │
   │                    │ ProcessRequestAsync()│                       │                        │
   │                    ├─────────────────────►│                       │                        │
   │                    │                      │                       │                        │
   │                    │                      │ SingleResponseAsync() │                        │
   │                    │                      │                       │                        │
   │                    │                      │ CancelTaskAsync()     │                        │
   │                    │                      ├──────────────────────►│                        │
   │                    │                      │                       │                        │
   │                    │                      │                       │ GetTaskAsync()         │
   │                    │                      │                       │ from TaskStore         │
   │                    │                      │                       │                        │
   │                    │                      │                       │ Check if task in       │
   │                    │                      │                       │ terminal state         │
   │                    │                      │                       │ (if yes, throw error)  │
   │                    │                      │                       │                        │
   │                    │                      │                       │ UpdateStatusAsync()    │
   │                    │                      │                       │ status: Canceled       │
   │                    │                      │                       │                        │
   │                    │                      │                       │ OnTaskCancelled()      │
   │                    │                      │                       ├───────────────────────►│
   │                    │                      │                       │                        │
   │                    │                      │                       │                        │ Cleanup resources
   │                    │                      │                       │                        │ Stop processing
   │                    │                      │                       │                        │
   │                    │                      │                       │◄───────────────────────┤
   │                    │                      │                       │                        │
   │                    │                      │  Return canceled task │                        │
   │                    │                      │◄──────────────────────┤                        │
   │                    │                      │                       │                        │
   │                    │  JsonRpcResponse     │                       │                        │
   │                    │◄─────────────────────┤                       │                        │
   │                    │                      │                       │                        │
   │  HTTP 200 OK       │                      │                       │                        │
   │  {                 │                      │                       │                        │
   │    "id": "...",    │                      │                       │                        │
   │    "result": {     │                      │                       │                        │
   │      "task": {     │                      │                       │                        │
   │        "id": "task123",                   │                       │                        │
   │        "status": { │                      │                       │                        │
   │          "state":  │                      │                       │                        │
   │          "canceled"│                      │                       │                        │
   │        }           │                      │                       │                        │
   │      }             │                      │                       │                        │
   │    }               │                      │                       │                        │
   │  }                 │                      │                       │                        │
   │◄───────────────────┤                      │                       │                        │
   │                    │                      │                       │                        │
```

---

## 6. Error Handling Flow

```
┌──────┐         ┌─────────────┐      ┌──────────────────┐      ┌─────────────┐
│Client│         │ASP.NET Core │      │A2AJsonRpc        │      │TaskManager  │
│      │         │Endpoint     │      │Processor         │      │             │
└──┬───┘         └──────┬──────┘      └────────┬─────────┘      └──────┬──────┘
   │                    │                      │                       │
   │  POST /travelagent │                      │                       │
   │  Invalid JSON      │                      │                       │
   ├───────────────────►│                      │                       │
   │                    │                      │                       │
   │                    │ ProcessRequestAsync()│                       │
   │                    ├─────────────────────►│                       │
   │                    │                      │                       │
   │                    │                      │ JsonException         │
   │                    │                      │ thrown during         │
   │                    │                      │ deserialization       │
   │                    │                      │                       │
   │                    │                      │ Catch A2AException    │
   │                    │                      │                       │
   │                    │                      │ Create error response │
   │                    │                      │ with error code       │
   │                    │                      │                       │
   │                    │  JsonRpcResponse     │                       │
   │                    │  (error)             │                       │
   │                    │◄─────────────────────┤                       │
   │                    │                      │                       │
   │  HTTP 200 OK       │                      │                       │
   │  {                 │                      │                       │
   │    "id": null,     │                      │                       │
   │    "error": {      │                      │                       │
   │      "code": -32700│                      │                       │
   │      "message":    │                      │                       │
   │       "Parse error"│                      │                       │
   │    }               │                      │                       │
   │  }                 │                      │                       │
   │◄───────────────────┤                      │                       │
   │                    │                      │                       │
   │                    │                      │                       │
   │  POST /travelagent │                      │                       │
   │  Valid JSON-RPC    │                      │                       │
   │  Unknown method    │                      │                       │
   ├───────────────────►│                      │                       │
   │                    │                      │                       │
   │                    │ ProcessRequestAsync()│                       │
   │                    ├─────────────────────►│                       │
   │                    │                      │                       │
   │                    │                      │ Method not in switch  │
   │                    │                      │                       │
   │                    │                      │ MethodNotFoundResponse│
   │                    │                      │                       │
   │                    │  JsonRpcResponse     │                       │
   │                    │◄─────────────────────┤                       │
   │                    │                      │                       │
   │  HTTP 200 OK       │                      │                       │
   │  {                 │                      │                       │
   │    "id": "123",    │                      │                       │
   │    "error": {      │                      │                       │
   │      "code": -32601│                      │                       │
   │      "message":    │                      │                       │
   │       "Method not  │                      │                       │
   │        found"      │                      │                       │
   │    }               │                      │                       │
   │  }                 │                      │                       │
   │◄───────────────────┤                      │                       │
   │                    │                      │                       │
```

---

## 7. Component Initialization at Startup

```
┌──────────┐         ┌──────────────┐      ┌─────────────┐      ┌─────────────────────┐
│Program.cs│         │WebApplication│      │TaskManager  │      │SemanticKernel       │
│          │         │              │      │             │      │TravelAgent          │
└────┬─────┘         └──────┬───────┘      └──────┬──────┘      └──────────┬──────────┘
     │                      │                     │                        │
     │ WebApplication.      │                     │                        │
     │ CreateBuilder()      │                     │                        │
     ├─────────────────────►│                     │                        │
     │                      │                     │                        │
     │ AddHttpClient()      │                     │                        │
     │ AddLogging()         │                     │                        │
     │ AddOpenTelemetry()   │                     │                        │
     │                      │                     │                        │
     │ app.Build()          │                     │                        │
     │◄─────────────────────┤                     │                        │
     │                      │                     │                        │
     │ new                  │                     │                        │
     │ SemanticKernelTravelAgent()                │                        │
     ├─────────────────────────────────────────────────────────────────────►│
     │                      │                     │                        │
     │                      │                     │                        │ Initialize Kernel
     │                      │                     │                        │ Add OpenAI/Azure
     │                      │                     │                        │ Add CurrencyPlugin
     │                      │                     │                        │ Create ChatAgent
     │                      │                     │                        │
     │ Agent created        │                     │                        │
     │◄─────────────────────────────────────────────────────────────────────┤
     │                      │                     │                        │
     │ new TaskManager()    │                     │                        │
     ├──────────────────────┼────────────────────►│                        │
     │                      │                     │                        │
     │                      │                     │ Initialize TaskStore   │
     │                      │                     │ (InMemory default)     │
     │                      │                     │                        │
     │ TaskManager created  │                     │                        │
     │◄─────────────────────┼─────────────────────┤                        │
     │                      │                     │                        │
     │ agent.Attach(        │                     │                        │
     │   taskManager)       │                     │                        │
     ├─────────────────────────────────────────────────────────────────────►│
     │                      │                     │                        │
     │                      │                     │                        │ Set callbacks:
     │                      │                     │                        │ OnTaskCreated
     │                      │                     │                        │ OnTaskUpdated
     │                      │                     │                        │ OnAgentCardQuery
     │                      │                     │                        │
     │                      │                     │◄────────────────────────┤
     │                      │                     │ taskManager.           │
     │                      │                     │ OnTaskCreated =        │
     │                      │                     │ ExecuteAgentTaskAsync  │
     │                      │                     │                        │
     │                      │                     │ taskManager.           │
     │                      │                     │ OnAgentCardQuery =     │
     │                      │                     │ GetAgentCardAsync      │
     │                      │                     │                        │
     │ Agent attached       │                     │                        │
     │◄─────────────────────────────────────────────────────────────────────┤
     │                      │                     │                        │
     │ app.MapA2A(          │                     │                        │
     │   taskManager,       │                     │                        │
     │   "/travelagent")    │                     │                        │
     ├─────────────────────►│                     │                        │
     │                      │                     │                        │
     │                      │ Register POST       │                        │
     │                      │ endpoint:           │                        │
     │                      │ /travelagent        │                        │
     │                      │ → A2AJsonRpc        │                        │
     │                      │   .ProcessRequestAsync│                      │
     │                      │                     │                        │
     │                      │                     │                        │
     │ app.MapWellKnown     │                     │                        │
     │ AgentCard(           │                     │                        │
     │   taskManager,       │                     │                        │
     │   "/travelagent")    │                     │                        │
     ├─────────────────────►│                     │                        │
     │                      │                     │                        │
     │                      │ Register GET        │                        │
     │                      │ endpoint:           │                        │
     │                      │ /.well-known/       │                        │
     │                      │   agent-card.json   │                        │
     │                      │ → taskManager       │                        │
     │                      │   .OnAgentCardQuery │                        │
     │                      │                     │                        │
     │                      │                     │                        │
     │ app.RunAsync()       │                     │                        │
     ├─────────────────────►│                     │                        │
     │                      │                     │                        │
     │                      │ Start listening     │                        │
     │                      │ on http://localhost │                        │
     │                      │      :5000          │                        │
     │                      │                     │                        │
```

---

## Key Components Explained

### app.MapA2A(taskManager, "/travelagent")

**Purpose**: Maps a JSON-RPC endpoint for A2A protocol communication

**What it does**:
1. Creates a POST endpoint at the specified path (`/travelagent`)
2. Routes incoming HTTP requests to `A2AJsonRpcProcessor.ProcessRequestAsync()`
3. Passes the `TaskManager` instance to handle all A2A operations

**Registered Endpoint**:
- **HTTP Method**: POST
- **Path**: `/travelagent`
- **Handler**: `A2AJsonRpcProcessor.ProcessRequestAsync(taskManager, request, cancellationToken)`

### app.MapWellKnownAgentCard(taskManager, "/travelagent")

**Purpose**: Enables agent discovery via standard .well-known endpoint

**What it does**:
1. Creates a GET endpoint at `/.well-known/agent-card.json`
2. Constructs agent URL from incoming request
3. Calls `taskManager.OnAgentCardQuery` to get agent capabilities
4. Returns the AgentCard as JSON

**Registered Endpoint**:
- **HTTP Method**: GET
- **Path**: `/.well-known/agent-card.json`
- **Returns**: AgentCard JSON with skills, capabilities, and metadata

---

## JSON-RPC Methods Supported

| Method | Type | Description |
|--------|------|-------------|
| `message/send` | Single Response | Send message, return complete task |
| `message/stream` | Streaming | Send message, stream task updates |
| `task/get` | Single Response | Retrieve task by ID |
| `task/cancel` | Single Response | Cancel an in-progress task |
| `task/subscribe` | Streaming | Resubscribe to existing task stream |
| `task/pushNotificationConfig/set` | Single Response | Configure push notifications |
| `task/pushNotificationConfig/get` | Single Response | Get push notification config |

---

## Event Types in Streaming

1. **AgentTask** - Initial task state
2. **TaskStatusUpdateEvent** - Status changes (Submitted → Working → Completed)
3. **TaskArtifactUpdateEvent** - Artifact additions (response parts)
4. **AgentMessage** - Direct messages (when OnMessageReceived is used)

---

## Error Codes

| Code | Name | Description |
|------|------|-------------|
| -32700 | Parse error | Invalid JSON |
| -32600 | Invalid Request | Invalid JSON-RPC format |
| -32601 | Method not found | Unknown method |
| -32602 | Invalid params | Invalid method parameters |
| -32603 | Internal error | Internal server error |
| -32000 | Task not found | Task ID doesn't exist |
| -32001 | Task not cancelable | Task in terminal state |

---

## Summary

The `app.MapA2A()` extension method:
1. Registers a POST endpoint for JSON-RPC communication
2. Routes all A2A protocol requests through `A2AJsonRpcProcessor`
3. Delegates task management to `TaskManager`
4. Invokes agent-specific handlers (OnTaskCreated, OnTaskUpdated, etc.)
5. Supports both single-response and streaming patterns
6. Handles errors with proper JSON-RPC error responses
7. Integrates with OpenTelemetry for distributed tracing

This architecture enables clean separation of concerns between protocol handling (A2A), task management (TaskManager), and agent logic (SemanticKernelTravelAgent).
