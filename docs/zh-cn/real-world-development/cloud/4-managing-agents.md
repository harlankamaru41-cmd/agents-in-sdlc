---
title: "练习 4 - 监视和管理智能体"
authors:
  - geektrainer
lastUpdated: 2026-06-30
---

前两课中，你让 Copilot 云智能体分别处理了三项任务，目标是改进用户体验和添加功能。虽然云智能体可以异步自主工作，但监视这些任务也很重要。

你可以使用多种工具管理分配给云智能体的任务，包括 GitHub.com 上的[智能体页面][agents-page]。在这个任务控制中心，可以查看所有有未关闭拉取请求（PR）的智能体任务、探索已执行的操作，还可以引导正在运行的会话。

本课将介绍如何：

- 使用智能体页面监视云智能体任务。
- 引导正在运行的会话添加功能。

## 场景

将任务分配给智能体以创建高对比度模式后，团队意识到还应添加浅色模式。既然智能体已经在更新网站样式并添加切换功能，顺便实现浅色模式也很合理。现在需要引导智能体，同时实现浅色模式和高对比度模式。

## 查看 Copilot 云智能体任务

查看当前分配给 Copilot 云智能体的任务状态。

1. 打开 [Copilot 智能体页面](https://github.com/copilot/agents)。
2. 查看主区域和左侧区域中的任务列表。这里应能看到你分配给 Copilot 的任务，包括：
    - 更新代码文档。
    - 生成用于修改游戏的 API。
    - 为网站添加高对比度模式。
3. 选择一个正在运行的任务，查看 Copilot 已执行的操作，例如：
    - 从存储库检出代码。
    - 创建 Copilot 的工作环境。
    - 设置 MCP 服务器。
    - 执行完成分配任务所需的其他步骤。

> [!NOTE]
> 具体步骤会因 Copilot 的工作状态和处理方式而异。

4. 同时查看右侧显示的 PR 面板，以便继续监视拉取请求及已更改的文件。

## 引导云智能体

了解正在运行的任务后，要求 Copilot 在实现高对比度模式时也添加浅色模式。

1. 选择与添加高对比度模式相关的会话。确切标题取决于 Copilot 使用的名称和当前工作状态。

    ![任务控制中心中的无障碍会话](../../../_images/ex6-accessibility-session.png)

2. 观察会话几分钟，直到 Copilot 完成设置并开始工作。此时会看到类似下方的消息。
3. 在 **引导 Copilot 工作中的活动会话（Steer active session while Copilot is working）** 对话框中输入以下提示：

    ```plaintext
    While we are working on a high contrast mode, let's also add a light mode. There should be a switch for this mode as well where users can select their desired display mode.
    ```

    ![智能体页面中的云智能体任务截图，突出显示“Steer active session while Copilot is working”对话框](../../../_images/ex6-steer-cloud-agent-task.png)

4. 按 <kbd>Enter</kbd> 发送提示。
5. 注意 Copilot 会确认收到提示，并将其纳入工作流程。

## 让 Copilot 继续工作

与之前一样，Copilot 会继续处理更新后的任务！它会先完成发送消息时正在执行的步骤，再将新请求纳入工作流程。

这个过程也需要几分钟，正好可以暂停一下，回顾至今学到和探索的内容。

## 总结与后续步骤

本课介绍了 Copilot 智能体页面，这是监视和引导 GitHub Copilot 云智能体任务的中心位置。在此任务控制中心，可以跟踪所有正在进行和已完成的任务、审查智能体正在执行的工作，还可以重定向进行中的任务，调整范围或补充指导。

本课探讨了以下内容：

- 使用任务控制中心和智能体页面监视云智能体任务。
- 重定向正在运行的会话以请求添加功能。

Copilot 正在完成无障碍功能，接下来可以[迭代改进 Copilot 创建的拉取请求][next-lesson]。

## 资源

- [Copilot 智能体页面][agents-page]
- [关于自定义智能体][custom-agents]

---

| [← 上一课：自定义智能体][previous-lesson] | [下一课：迭代改进 Copilot 的工作 →][next-lesson] |
|:--|--:|

[previous-lesson]: ../3-custom-agents/
[next-lesson]: ../5-iterating/
[agents-page]: https://github.blog/changelog/2025-07-03-agents-page-for-copilot-coding-agent-in-public-preview
[custom-agents]: https://docs.github.com/copilot/concepts/agents/cloud-agent/about-custom-agents
