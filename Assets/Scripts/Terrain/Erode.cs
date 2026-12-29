using UnityEngine;

public static class Erode
{
    // give headroom to droplets by keeping the domain above the floor with room to spare
    const float ErosionHeadroom = 0.15f;

    public static ErosionResult Run(
        ComputeShader shader,
        float[] sourceMap,
        int resolution,
        ErosionSettings settings)
    {
        if (shader == null)
        {
            Debug.LogError("Missing erosion compute shader.");
            return new ErosionResult(sourceMap, new float[sourceMap.Length]);
        }

        if (sourceMap == null || sourceMap.Length == 0)
        {
            return new ErosionResult(sourceMap, new float[0]);
        }

        float fieldMin = float.MaxValue;
        float fieldMax = float.MinValue;

        for (int i = 0; i < sourceMap.Length; i++)
        {
            if (sourceMap[i] < fieldMin) fieldMin = sourceMap[i];
            if (sourceMap[i] > fieldMax) fieldMax = sourceMap[i];
        }

        float fieldRange = fieldMax - fieldMin;

        // prevent division by 0 in case of perfectly flat field
        if (fieldRange <= 0f)
        {
            return new ErosionResult(
                (float[])sourceMap.Clone(),
                new float[sourceMap.Length]);
        }

        // source -> [ErosionHeadroom, 1]
        float toShaderScale = (1f - ErosionHeadroom) / fieldRange;
        float toShaderOffset = ErosionHeadroom - fieldMin * toShaderScale;

        int kernel = shader.FindKernel("CSMain");

        int paddedSize = resolution + settings.brushRadius * 2;
        int totalSize = paddedSize * paddedSize;

        float[] map = new float[totalSize];
        float[] flowMap = new float[totalSize];
        
        // replicate edge pixels so the field continues flat past its bounds 
        for (int y = 0; y < paddedSize; y++)
        {
            int srcY =
                Mathf.Clamp(y - settings.brushRadius, 0, resolution - 1);

            for (int x = 0; x < paddedSize; x++)
            {
                int srcX =
                    Mathf.Clamp(x - settings.brushRadius, 0, resolution - 1);

                map[y * paddedSize + x] =
                    sourceMap[srcY * resolution + srcX] * toShaderScale +
                    toShaderOffset;
            }
        }

        var brush = BuildBrush(settings.brushRadius, paddedSize);

        int[] randomIndices = new int[settings.iterations];

        for (int i = 0; i < settings.iterations; i++)
        {
            int rx = Random.Range(
                settings.brushRadius,
                resolution + settings.brushRadius);

            int ry = Random.Range(
                settings.brushRadius,
                resolution + settings.brushRadius);

            randomIndices[i] = ry * paddedSize + rx;
        }

        ComputeBuffer mapBuffer = null;
        ComputeBuffer randomBuffer = null;
        ComputeBuffer brushIndexBuffer = null;
        ComputeBuffer brushWeightBuffer = null;
        ComputeBuffer flowBuffer = null;

        try
        {
            mapBuffer = new ComputeBuffer(map.Length, sizeof(float));
            randomBuffer = new ComputeBuffer(randomIndices.Length, sizeof(int));
            brushIndexBuffer = new ComputeBuffer(brush.indices.Length, sizeof(int));
            brushWeightBuffer = new ComputeBuffer(brush.weights.Length, sizeof(float));
            flowBuffer = new ComputeBuffer(flowMap.Length, sizeof(float));

            mapBuffer.SetData(map);
            randomBuffer.SetData(randomIndices);
            brushIndexBuffer.SetData(brush.indices);
            brushWeightBuffer.SetData(brush.weights);
            flowBuffer.SetData(flowMap);

            shader.SetBuffer(kernel, "map", mapBuffer);
            shader.SetBuffer(kernel, "randomIndices", randomBuffer);
            shader.SetBuffer(kernel, "brushIndices", brushIndexBuffer);
            shader.SetBuffer(kernel, "brushWeights", brushWeightBuffer);
            shader.SetBuffer(kernel, "flowMap", flowBuffer);

            shader.SetInt("mapSize", paddedSize);
            shader.SetInt("brushLength", brush.indices.Length);
            shader.SetInt("borderSize", settings.brushRadius);

            shader.SetInt("maxLifetime", settings.maxLifetime);

            shader.SetFloat("inertia", settings.inertia);
            shader.SetFloat("sedimentCapacityFactor", settings.sedimentCapacityFactor);
            shader.SetFloat("minSedimentCapacity", settings.minSedimentCapacity);
            shader.SetFloat("depositSpeed", settings.depositSpeed);
            shader.SetFloat("erodeSpeed", settings.erodeSpeed);
            shader.SetFloat("evaporateSpeed", settings.evaporateSpeed);
            shader.SetFloat("gravity", settings.gravity);
            shader.SetFloat("startSpeed", settings.startSpeed);
            shader.SetFloat("startWater", settings.startWater);
            shader.SetFloat("flowStrength", settings.flowStrength);
            shader.SetFloat("flowExponent", settings.flowExponent);

            int groups = Mathf.CeilToInt(settings.iterations / 1024f);

            shader.Dispatch(kernel, groups, 1, 1);

            mapBuffer.GetData(map);
            flowBuffer.GetData(flowMap);
        }
        finally
        {
            mapBuffer?.Release();
            randomBuffer?.Release();
            brushIndexBuffer?.Release();
            brushWeightBuffer?.Release();
            flowBuffer?.Release();
        }

        float maxFlow = 0f;

        for (int i = 0; i < flowMap.Length; i++)
        {
            if (flowMap[i] > maxFlow)
                maxFlow = flowMap[i];
        }

        if (maxFlow > 0f)
        {
            for (int i = 0; i < flowMap.Length; i++)
            {
                flowMap[i] /= maxFlow;
            }
        }

        float[] finalMap = new float[resolution * resolution];
        float[] finalFlow = new float[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int src =
                    (y + settings.brushRadius) * paddedSize +
                    (x + settings.brushRadius);

                int dst = y * resolution + x;

                // back out of the shaders domain into the noise graphs
                finalMap[dst] = (map[src] - toShaderOffset) / toShaderScale;
                finalFlow[dst] = flowMap[src];
            }
        }

        return new ErosionResult(
            finalMap,
            finalFlow
        );
    }

    static BrushData BuildBrush(int radius, int mapSize)
    {
        System.Collections.Generic.List<int> ids =
            new System.Collections.Generic.List<int>();

        System.Collections.Generic.List<float> weights =
            new System.Collections.Generic.List<float>();

        float sum = 0f;

        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                float sqr = x * x + y * y;

                if (sqr < radius * radius)
                {
                    ids.Add(y * mapSize + x);

                    float w = 1f - Mathf.Sqrt(sqr) / radius;

                    sum += w;
                    weights.Add(w);
                }
            }
        }

        for (int i = 0; i < weights.Count; i++)
            weights[i] /= sum;

        return new BrushData
        {
            indices = ids.ToArray(),
            weights = weights.ToArray()
        };
    }

    struct BrushData
    {
        public int[] indices;
        public float[] weights;
    }
}
