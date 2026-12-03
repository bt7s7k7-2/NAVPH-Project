{
    const template = new Map([
        ["Script:", "story_begin:"],
        ["Npc1 interaction:", "npc_jar:"],
        ["Things that have changed:", "END"]
    ])

    const lines = [...document.querySelectorAll(".doc-content > p")]
    /** @type {string[]} */
    const output = []

    const indent = "    "
    let i = -1

    for (const line of lines) {
        i++
        let lineRaw = line.innerText
        console.log(`${i}: ${lineRaw}`)

        if (lineRaw[0] == "(") {
            output.push(`${indent}// ${lineRaw.slice(1, -1)}`)
            continue
        }

        const templated = template.get(lineRaw.trim())
        if (templated != null) {
            if (templated == "END") break
            if (templated != "") output.push(templated)
            continue
        }

        const elements = [...line.children]

        if (elements[0].getAttribute("style").includes("background-color")) {
            const specifier = elements.shift()
            const specifierText = specifier.innerText
            let characterName = (specifierText.match(/(.*?):/)?.[1] ?? specifierText).toLowerCase().replaceAll(" ", "_")
            if (characterName == "you") characterName = "player"
            output.push(`${indent}c_${characterName}`)
        }

        let targetDepth = 1
        let note = ""
        if (elements.length > 0 && elements[0].getAttribute("style").includes("color:#e06666")) {
            targetDepth = 2
            note = elements[0].innerText
            elements.shift()
        } else if (elements.length > 0 && elements[0].getAttribute("style").includes("color:#e69138")) {
            targetDepth = 3
            note = elements[0].innerText
            elements.shift()
        }

        let lineContent = elements.map(v => v.getAttribute("style").includes("color:#999999") ? `/* ${v.innerText} */` : v.innerText).join("").trim()

        const prefix = `${indent.repeat(targetDepth)}${note ? `/* ${note.trim()} */ ` : ""}`

        if (lineContent.startsWith(":")) lineContent = lineContent.slice(1).trim()

        if (!lineContent) {
            if (note) output.push(prefix)
            continue
        }

        if (lineContent.startsWith("<")) {
            output.push(`${prefix}// ${lineContent}`)
            continue
        }

        if (lineContent.includes("\n")) {
            for (const inner of lineContent.split("\n")) {
                output.push(`${prefix}\\ ${inner}`)
            }
        } else {
            output.push(`${prefix}\\ ${lineContent}`)
        }
    }

    const result = output.join("\n")
        .replace(/\\ Option(\d):/g, "/* Option$1 */ \\")
        .replace(/…/g, "...")
    console.log(result)
    console.dir([result])
}
