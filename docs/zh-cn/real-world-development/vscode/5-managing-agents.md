---
title: "练习 5 - 监视和管理智能体"
authors:
  - geektrainer
lastUpdated: 2026-06-30
---

| [← 上一课：自定义智能体][previous-lesson] |
|:--|

使用 GitHub Copilot 智能体模式时，它会自主探索代码库、提出更改、编辑文件并运行命令。由于 Copilot 正在本机实时工作，VS Code 中的 Copilot Chat 会持续显示每次工具调用和文件编辑。你可以直接在聊天中审查各项差异、接受或拒绝单个更改，并通过后续提示引导对话、完善或扩展工作，无需离开编辑器。

本练习将介绍如何：

- 实时监视无障碍智能体的工作。
- 审查并接受建议的文件编辑。
- 在会话进行中引导智能体，除高对比度模式外再添加浅色模式切换。

## 场景

你在[练习 4][previous-lesson]中使用的无障碍自定义智能体正在实现高对比度模式。工作进行期间，设计团队又提出了一项需求：还需要一个浅色模式切换，以便偏好较亮界面的用户切换使用。无需从头开始新对话，可以引导现有会话扩展功能。

## 监视 Copilot 的进度

Copilot Chat 视图会显示智能体执行的每个步骤，包括探索的文件、运行的命令和建议的编辑。每项文件编辑都会以内联方式显示差异，并提供 **保留**/**撤销**控件。

1. 从练习 4 返回 Copilot Chat 视图。
2. 智能体工作时，滚动聊天内容，查看每次工具调用。你会看到文件读取、文件编辑以及它请求运行的终端命令。
3. 智能体建议编辑文件时，聊天中会以内联方式显示差异：
    - 选择 **保留**接受更改。
    - 选择 **撤销**恢复更改，让智能体重新尝试。
4. 也可以打开聊天顶部的 **已更改的文件（Files changed）** 指示器，查看智能体在此会话中修改的完整文件列表。

> [!NOTE]
> 如果工具调用请求权限（例如运行终端命令），智能体会暂停并显示 **允许**提示。只批准你信任的命令。

5. 等待智能体完成高对比度模式实现。完成时会显示总结更改内容的消息。

## 引导智能体添加浅色模式

高对比度模式完成后，可以在同一对话中继续添加浅色模式切换。由于继续使用同一聊天会话，智能体会保留之前工作的全部上下文，包括涉及的组件、样式方案和本地存储模式。

1. 在 Copilot Chat 输入框中发送以下后续提示：

    ```plaintext
    Nice work! Now add a light-mode toggle alongside the high-contrast toggle. Light mode should follow the same pattern — persist via local storage and be accessible from the same area of the UI. The user should be able to enable high-contrast and light mode independently.
    ```

2. 智能体会继续处理任务，探索已有更改，并提出添加浅色模式的修改。
3. 与高对比度模式一样，逐项审查新更改。使用 **保留**或**撤销**操作处理每个差异。
4. 如果智能体的实现方向不符合预期，例如尝试以不喜欢的方式重构切换 UI，可以选择聊天输入框旁的 **停止**按钮，再发送说明性的后续消息。

> [!TIP]
> 引导正在进行的会话比从头开始更快。可以用后续提示要求调整（“简化 CSS，改用 CSS 变量而不是重复选择器”）、纠正方向（“不要新增第三个切换项，把浅色模式整合到现有设置面板中”），或扩展范围（“还要为两个切换项添加键盘快捷键”）。

## 审查工作集

提交之前，快速审查智能体修改的所有内容。

1. 在 VS Code 中打开 **源代码管理（Source Control）** 视图。
2. 审查完整的已更改文件列表。应能看到 Astro 组件、样式和相关测试的更新。
3. 打开几个已更改文件，检查差异。确认实现符合自定义智能体提供的无障碍模式，包括 ARIA 属性、键盘导航、语义化 HTML 和本地存储。
4. 确认满意后，在 Source Control 面板中暂存并提交更改。下一课会发布这些更改。

## 总结与后续步骤

你使用 Copilot Chat 智能体模式监视和引导正在进行的会话：逐项审查文件编辑、接受或拒绝更改，并通过后续提示扩展工作，同时保留现有上下文。

本课介绍了以下内容：

- 实时监视智能体的工作。
- 接受或拒绝单个文件编辑。
- 使用后续提示引导进行中的会话。

在[下一课][next-lesson]中，将无障碍功能作为拉取请求发布，并审查本实验中本地自定义智能体生成的更改。

## 资源

- [VS Code 中的 Copilot Chat][copilot-chat-vscode]
- [使用智能体模式][agent-mode]

---

| [← 上一课：自定义智能体][previous-lesson] | [下一课：迭代改进 Copilot 的工作 →][next-lesson] |
|:--|--:|

[previous-lesson]: ../4-custom-agents/
[next-lesson]: ../6-iterating/
[copilot-chat-vscode]: https://code.visualstudio.com/docs/copilot/chat/copilot-chat
[agent-mode]: https://code.visualstudio.com/docs/copilot/chat/chat-agent-mode
