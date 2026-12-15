Shader "Custom/Mask"
{
    Properties
    {

    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Zwrite Off
        }
    }
}
